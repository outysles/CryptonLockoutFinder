using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Net;
using System.Security;
using System.Xml.Linq;

namespace Crypton.LockoutFinder.Core;

public sealed class LockoutScanner
{
    public async Task<ScanResult> ScanAsync(
        IReadOnlyList<AdServer> servers,
        SavedCredential? credential,
        string? accountFilter,
        EventTimeSettings timeSettings,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        var result = new ScanResult
        {
            QueryAccount = string.IsNullOrWhiteSpace(accountFilter) ? null : accountFilter.Trim(),
            TimeWindowLabel = EventTimeWindow.Describe(timeSettings),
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
                    var events = await Task.Run(() => QueryLockoutEvents(server.Host, netCred, plainPwd, accountFilter, timeSettings, ct), ct)
                        .ConfigureAwait(false);
                    result.Events.AddRange(events);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result.Warnings.Add($"{server.Host}: {LfErrors.ToTurkish(ex)}");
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
        EventTimeSettings timeSettings,
        CancellationToken ct)
    {
        var (startUtc, endUtc) = EventTimeWindow.Resolve(timeSettings);
        var startStr = startUtc.ToString("o", CultureInfo.InvariantCulture);
        var endStr = endUtc.ToString("o", CultureInfo.InvariantCulture);
        var xpath = $"*[System[(EventID=4740) and TimeCreated[@SystemTime>='{startStr}' and @SystemTime<='{endStr}']]]";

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

    private static SecureString ToSecure(string s)
    {
        var ss = new SecureString();
        foreach (var c in s) ss.AppendChar(c);
        ss.MakeReadOnly();
        return ss;
    }
}
