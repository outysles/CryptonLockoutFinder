using System.Diagnostics.Eventing.Reader;
using System.DirectoryServices.Protocols;
using System.Globalization;
using System.Net;
using System.Security;
using System.Text;
using System.Xml.Linq;

namespace Crypton.LockoutFinder.Core;

public sealed class LockoutScanner
{
    public async Task<ScanResult> ScanAsync(
        IReadOnlyList<AdServer> servers,
        SavedCredential? credential,
        string? accountFilter,
        int lookbackHours,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        var result = new ScanResult
        {
            QueryAccount = string.IsNullOrWhiteSpace(accountFilter) ? null : accountFilter.Trim(),
            LookbackHours = lookbackHours,
        };

        var enabled = servers.Where(s => s.Enabled && !string.IsNullOrWhiteSpace(s.Host)).ToList();
        if (enabled.Count == 0)
        {
            result.Warnings.Add("Etkin AD sunucusu yok. Ayarlar → Sunucular menüsünden ekleyin.");
            return result;
        }

        NetworkCredential? netCred = null;
        string? plainPwd = null;
        try
        {
            if (credential != null)
            {
                netCred = CredHelper.ToNetworkCredential(credential);
                plainPwd = netCred.Password;
            }

            foreach (var server in enabled)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new ScanProgress { Server = server.Host, Phase = "Olay günlüğü", Detail = "4740" });
                try
                {
                    var events = await Task.Run(() => QueryLockoutEvents(server.Host, netCred, plainPwd, accountFilter, lookbackHours, ct), ct)
                        .ConfigureAwait(false);
                    result.Events.AddRange(events);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result.Warnings.Add($"{server.Host} (olay): {LfErrors.ToTurkish(ex)}");
                }

                ct.ThrowIfCancellationRequested();
                progress?.Report(new ScanProgress { Server = server.Host, Phase = "LDAP", Detail = "lockoutTime" });
                try
                {
                    var accounts = await Task.Run(() => QueryLockedAccounts(server.Host, netCred, accountFilter, ct), ct)
                        .ConfigureAwait(false);
                    foreach (var a in accounts)
                    {
                        if (result.Accounts.Any(x => string.Equals(x.DistinguishedName, a.DistinguishedName, StringComparison.OrdinalIgnoreCase)))
                            continue;
                        result.Accounts.Add(a);
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result.Warnings.Add($"{server.Host} (LDAP): {LfErrors.ToTurkish(ex)}");
                }
            }

            result.Events = result.Events
                .OrderByDescending(e => e.TimeUtc)
                .ThenBy(e => e.Account, StringComparer.OrdinalIgnoreCase)
                .ToList();
            result.FinishedUtc = DateTime.UtcNow;
            return result;
        }
        finally
        {
            if (plainPwd != null)
            {
                var chars = plainPwd.ToCharArray();
                Array.Clear(chars);
            }
        }
    }

    private static List<LockoutEvent> QueryLockoutEvents(
        string server,
        NetworkCredential? cred,
        string? plainPwd,
        string? accountFilter,
        int lookbackHours,
        CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddHours(-Math.Clamp(lookbackHours, 1, 720));
        // Event Log query: UTC time in ISO-like form for SystemTime
        var sinceStr = since.ToString("o", CultureInfo.InvariantCulture);
        var xpath = $"*[System[(EventID=4740) and TimeCreated[@SystemTime>='{sinceStr}']]]";

        EventLogSession? session = null;
        EventLogReader? reader = null;
        try
        {
            if (cred != null && plainPwd != null)
            {
                var (domain, user) = (cred.Domain, cred.UserName);
                session = new EventLogSession(server, domain, user, ToSecure(plainPwd), SessionAuthentication.Default);
            }
            else
            {
                session = new EventLogSession(server);
            }

            var query = new EventLogQuery("Security", PathType.LogName, xpath) { Session = session, ReverseDirection = true };
            reader = new EventLogReader(query);
            var list = new List<LockoutEvent>();
            const int maxEvents = 2000;
            for (var i = 0; i < maxEvents; i++)
            {
                ct.ThrowIfCancellationRequested();
                EventRecord? rec;
                try { rec = reader.ReadEvent(); }
                catch (EventLogException) { break; }
                if (rec == null) break;
                using (rec)
                {
                    var ev = Parse4740(rec, server);
                    if (ev == null) continue;
                    if (!string.IsNullOrWhiteSpace(accountFilter) &&
                        !ev.Account.Equals(accountFilter.Trim(), StringComparison.OrdinalIgnoreCase) &&
                        !($"{ev.AccountDomain}\\{ev.Account}").Equals(accountFilter.Trim(), StringComparison.OrdinalIgnoreCase))
                        continue;
                    list.Add(ev);
                }
            }
            return list;
        }
        finally
        {
            reader?.Dispose();
            session?.Dispose();
        }
    }

    private static LockoutEvent? Parse4740(EventRecord rec, string server)
    {
        try
        {
            var xml = rec.ToXml();
            var doc = XDocument.Parse(xml);
            XNamespace ns = "http://schemas.microsoft.com/win/2004/08/events/event";
            string? Data(string name) =>
                doc.Descendants(ns + "Data")
                    .FirstOrDefault(e => (string?)e.Attribute("Name") == name)?.Value;

            var account = Data("TargetUserName") ?? "";
            if (string.IsNullOrWhiteSpace(account)) return null;

            return new LockoutEvent
            {
                EventId = rec.Id,
                TimeUtc = rec.TimeCreated?.ToUniversalTime() ?? DateTime.UtcNow,
                Account = account,
                AccountDomain = Data("TargetDomainName") ?? "",
                CallerComputer = Data("CallerComputerName") ?? "",
                DomainController = server,
                TargetSid = Data("TargetSid"),
            };
        }
        catch
        {
            return null;
        }
    }

    private static List<AccountLockStatus> QueryLockedAccounts(
        string server,
        NetworkCredential? cred,
        string? accountFilter,
        CancellationToken ct)
    {
        using var conn = new LdapConnection(new LdapDirectoryIdentifier(server, 389, false, false));
        conn.SessionOptions.ProtocolVersion = 3;
        conn.SessionOptions.Sealing = true;
        conn.SessionOptions.Signing = true;
        conn.Timeout = TimeSpan.FromSeconds(30);

        conn.AuthType = AuthType.Negotiate;
        if (cred != null)
            conn.Credential = cred;

        conn.Bind();

        var baseDn = DiscoverBaseDn(conn);
        // lockoutTime != 0 → kilidi açık hesaplar; belirli hesap için sAMAccountName filtresi
        string filter;
        if (!string.IsNullOrWhiteSpace(accountFilter))
        {
            var sam = EscapeLdap(accountFilter.Trim());
            // DOMAIN\user veya UPN gelirse sadece sAM kısmını al
            var slash = sam.LastIndexOf('\\');
            if (slash >= 0) sam = sam[(slash + 1)..];
            var at = sam.IndexOf('@');
            if (at > 0) sam = sam[..at];
            filter = $"(&(objectCategory=person)(objectClass=user)(sAMAccountName={sam}))";
        }
        else
        {
            filter = "(&(objectCategory=person)(objectClass=user)(lockoutTime>=1))";
        }

        var req = new SearchRequest(baseDn, filter, SearchScope.Subtree,
            "sAMAccountName", "distinguishedName", "lockoutTime", "badPwdCount");
        req.Controls.Add(new PageResultRequestControl(500));

        var list = new List<AccountLockStatus>();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var resp = (SearchResponse)conn.SendRequest(req);
            foreach (SearchResultEntry entry in resp.Entries)
            {
                var lockoutRaw = GetAttr(entry, "lockoutTime");
                var lockoutFileTime = ParseFileTime(lockoutRaw);
                var isLocked = lockoutFileTime is > 0;
                // Belirli hesap sorgusunda kilitli olmasa da durumu göster
                if (string.IsNullOrWhiteSpace(accountFilter) && !isLocked) continue;

                list.Add(new AccountLockStatus
                {
                    SamAccountName = GetAttr(entry, "sAMAccountName") ?? "",
                    DistinguishedName = entry.DistinguishedName,
                    IsLocked = isLocked,
                    LockoutTimeUtc = lockoutFileTime is > 0
                        ? DateTime.FromFileTimeUtc(lockoutFileTime.Value)
                        : null,
                    BadPwdCount = int.TryParse(GetAttr(entry, "badPwdCount"), out var b) ? b : 0,
                    Server = server,
                });
            }

            var page = resp.Controls.OfType<PageResultResponseControl>().FirstOrDefault();
            if (page == null || page.Cookie.Length == 0) break;
            req.Controls.Clear();
            req.Controls.Add(new PageResultRequestControl(500) { Cookie = page.Cookie });
        }

        return list;
    }

    private static string DiscoverBaseDn(LdapConnection conn)
    {
        var req = new SearchRequest("", "(objectClass=*)", SearchScope.Base, "defaultNamingContext");
        var resp = (SearchResponse)conn.SendRequest(req);
        if (resp.Entries.Count > 0)
        {
            var v = GetAttr(resp.Entries[0], "defaultNamingContext");
            if (!string.IsNullOrEmpty(v)) return v;
        }
        throw new InvalidOperationException("defaultNamingContext okunamadı.");
    }

    private static string? GetAttr(SearchResultEntry entry, string name)
    {
        if (!entry.Attributes.Contains(name)) return null;
        var a = entry.Attributes[name];
        if (a == null || a.Count == 0) return null;
        return a[0]?.ToString();
    }

    private static long? ParseFileTime(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return v;
        return null;
    }

    private static string EscapeLdap(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            sb.Append(c switch
            {
                '\\' => @"\5c",
                '*' => @"\2a",
                '(' => @"\28",
                ')' => @"\29",
                '\0' => @"\00",
                '/' => @"\2f",
                _ => c.ToString(),
            });
        }
        return sb.ToString();
    }

    private static SecureString ToSecure(string s)
    {
        var ss = new SecureString();
        foreach (var c in s) ss.AppendChar(c);
        ss.MakeReadOnly();
        return ss;
    }
}
