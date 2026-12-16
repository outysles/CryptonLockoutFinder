namespace Crypton.LockoutFinder.Core;

public enum EventTimeMode
{
    Lookback,
    Range,
}

public sealed class EventTimeSettings
{
    public EventTimeMode Mode { get; set; } = EventTimeMode.Lookback;
    public int LookbackHours { get; set; } = 24;
    public int LookbackMinutes { get; set; }
    /// <summary>Yerel saat diliminde aralık başı.</summary>
    public DateTime? RangeStartLocal { get; set; }
    /// <summary>Yerel saat diliminde aralık sonu.</summary>
    public DateTime? RangeEndLocal { get; set; }

    public static EventTimeSettings FromAppSettings(AppSettings s) => new()
    {
        Mode = s.TimeMode,
        LookbackHours = s.LookbackHours,
        LookbackMinutes = s.LookbackMinutes,
        RangeStartLocal = s.RangeStartLocal,
        RangeEndLocal = s.RangeEndLocal,
    };

    public void ApplyTo(AppSettings s)
    {
        s.TimeMode = Mode;
        s.LookbackHours = LookbackHours;
        s.LookbackMinutes = LookbackMinutes;
        s.RangeStartLocal = RangeStartLocal;
        s.RangeEndLocal = RangeEndLocal;
    }
}

public static class EventTimeWindow
{
    public static (DateTime StartUtc, DateTime EndUtc) Resolve(EventTimeSettings settings)
    {
        if (settings.Mode == EventTimeMode.Range)
        {
            var start = settings.RangeStartLocal ?? DateTime.Today;
            var end = settings.RangeEndLocal ?? DateTime.Now;
            if (end < start) (start, end) = (end, start);
            return (DateTime.SpecifyKind(start, DateTimeKind.Local).ToUniversalTime(),
                DateTime.SpecifyKind(end, DateTimeKind.Local).ToUniversalTime());
        }

        var minutes = Math.Clamp(settings.LookbackHours, 0, 720) * 60 + Math.Clamp(settings.LookbackMinutes, 0, 59);
        minutes = Math.Max(1, Math.Min(minutes, 720 * 60));
        var endUtc = DateTime.UtcNow;
        return (endUtc.AddMinutes(-minutes), endUtc);
    }

    public static string Describe(EventTimeSettings settings)
    {
        if (settings.Mode == EventTimeMode.Range)
        {
            var start = settings.RangeStartLocal ?? DateTime.Today;
            var end = settings.RangeEndLocal ?? DateTime.Now;
            return $"{start:yyyy-MM-dd HH:mm} – {end:yyyy-MM-dd HH:mm} (yerel)";
        }

        var parts = new List<string>();
        if (settings.LookbackHours > 0) parts.Add($"{settings.LookbackHours} sa");
        if (settings.LookbackMinutes > 0) parts.Add($"{settings.LookbackMinutes} dk");
        return parts.Count > 0 ? $"Son {string.Join(" ", parts)}" : "Son 1 dk";
    }
}