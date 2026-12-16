namespace Crypton.LockoutFinder.Core;

public sealed class AdServer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>DC FQDN veya IP (örn. dc01.ornek.local).</summary>
    public string Host { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class AppSettings
{
    public List<AdServer> Servers { get; set; } = [];
    public EventTimeMode TimeMode { get; set; } = EventTimeMode.Lookback;
    public int LookbackHours { get; set; } = 24;
    public int LookbackMinutes { get; set; }
    public DateTime? RangeStartLocal { get; set; }
    public DateTime? RangeEndLocal { get; set; }
}

/// <summary>Security 4740 (hesap kilidi) olayı.</summary>
public sealed class LockoutEvent
{
    public int EventId { get; set; } = 4740;
    public DateTime TimeUtc { get; set; }
    public string Account { get; set; } = "";
    public string AccountDomain { get; set; } = "";
    public string CallerComputer { get; set; } = "";
    public string DomainController { get; set; } = "";
    public string? TargetSid { get; set; }
    public string? Message { get; set; }
}

/// <summary>LDAP üzerinden okunan kilit durumu.</summary>
public sealed class AccountLockStatus
{
    public string SamAccountName { get; set; } = "";
    public string DistinguishedName { get; set; } = "";
    public bool IsLocked { get; set; }
    public DateTime? LockoutTimeUtc { get; set; }
    public int BadPwdCount { get; set; }
    public string? Server { get; set; }
}

public sealed class ScanProgress
{
    public string Server { get; set; } = "";
    public string Phase { get; set; } = "";
    public string? Detail { get; set; }
}

public sealed class ScanResult
{
    public List<LockoutEvent> Events { get; set; } = [];
    public List<AccountLockStatus> Accounts { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public DateTime FinishedUtc { get; set; } = DateTime.UtcNow;
    public string? QueryAccount { get; set; }
    public string TimeWindowLabel { get; set; } = "";
}

public static class AppPaths
{
    public static string DataDir()
    {
        var env = Environment.GetEnvironmentVariable("CRYPTON_LF_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Crypton", "LockoutFinder");
    }
}
