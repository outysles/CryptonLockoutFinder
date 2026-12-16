using System.Globalization;
using System.Text;

namespace Crypton.LockoutFinder.Core;

public static class Export
{
    public static void WriteCsv(ScanResult result, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("EventID,ZamanUtc,Hesap,EtkiAlani,KaynakBilgisayar,DomainController,SID");
        foreach (var e in result.Events)
        {
            sb.Append(e.EventId).Append(',')
              .Append(Csv(e.TimeUtc.ToString("o", CultureInfo.InvariantCulture))).Append(',')
              .Append(Csv(e.Account)).Append(',')
              .Append(Csv(e.AccountDomain)).Append(',')
              .Append(Csv(e.CallerComputer)).Append(',')
              .Append(Csv(e.DomainController)).Append(',')
              .Append(Csv(e.TargetSid ?? "")).AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static void WriteMarkdown(ScanResult result, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Crypton Lockout Finder");
        sb.AppendLine();
        sb.AppendLine($"- Sorgu: {(result.QueryAccount ?? "(tüm kilitler)")}");
        sb.AppendLine($"- Pencere: son {result.LookbackHours} saat");
        sb.AppendLine($"- Bitiş (UTC): {result.FinishedUtc:o}");
        sb.AppendLine();
        sb.AppendLine("## Olaylar (4740)");
        sb.AppendLine();
        sb.AppendLine("| Zaman (UTC) | Hesap | Kaynak | DC |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var e in result.Events)
        {
            sb.Append("| ").Append(e.TimeUtc.ToString("yyyy-MM-dd HH:mm:ss"))
              .Append(" | ").Append(Md($"{e.AccountDomain}\\{e.Account}".Trim('\\')))
              .Append(" | ").Append(Md(e.CallerComputer))
              .Append(" | ").Append(Md(e.DomainController))
              .AppendLine(" |");
        }
        if (result.Accounts.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## LDAP kilit durumu");
            sb.AppendLine();
            sb.AppendLine("| Hesap | Kilitli | LockoutTime (UTC) | badPwdCount | Sunucu |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var a in result.Accounts)
            {
                sb.Append("| ").Append(Md(a.SamAccountName))
                  .Append(" | ").Append(a.IsLocked ? "Evet" : "Hayır")
                  .Append(" | ").Append(a.LockoutTimeUtc?.ToString("yyyy-MM-dd HH:mm:ss") ?? "")
                  .Append(" | ").Append(a.BadPwdCount)
                  .Append(" | ").Append(Md(a.Server ?? ""))
                  .AppendLine(" |");
            }
        }
        if (result.Warnings.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Uyarılar");
            foreach (var w in result.Warnings) sb.Append("- ").AppendLine(w);
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string Csv(string s)
    {
        if (s.Length > 0 && (s[0] is '=' or '+' or '-' or '@')) s = "'" + s;
        if (s.Contains('"') || s.Contains(',') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    private static string Md(string s) => s.Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");
}
