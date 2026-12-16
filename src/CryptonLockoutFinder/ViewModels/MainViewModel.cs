using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Crypton.App.Mvvm;
using Crypton.App.Services;
using Crypton.LockoutFinder.Core;
using Microsoft.Win32;

namespace Crypton.App.ViewModels;

public enum AppPage { Search, Servers, Credentials }

public sealed class MainViewModel : ObservableObject
{
    private readonly SettingsStore _settingsStore;
    private readonly CredentialStore _credStore;
    private readonly LockoutScanner _scanner = new();
    private CancellationTokenSource? _cts;

    private AppPage _page = AppPage.Search;
    private string _accountQuery = "";
    private EventTimeMode _timeMode = EventTimeMode.Lookback;
    private int _lookbackHours = 24;
    private int _lookbackMinutes;
    private DateTime? _rangeStartDate;
    private string _rangeStartTimeText = "00:00";
    private DateTime? _rangeEndDate;
    private string _rangeEndTimeText = "23:59";
    private string _status = "";
    private bool _isBusy;
    private ScanResult? _result;
    private LockoutEvent? _selectedEvent;
    private string _savedUserDisplay = "";
    private bool _hasSavedCredential;
    private string _newServerHost = "";
    private string _newServerName = "";
    private AdServer? _selectedServer;

    public MainViewModel(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        _settingsStore = new SettingsStore(dataDir);
        _credStore = new CredentialStore(dataDir);

        var settings = _settingsStore.Load();
        foreach (var s in settings.Servers)
            Servers.Add(s);

        TimeMode = settings.TimeMode;
        LookbackHours = settings.LookbackHours is >= 0 and <= 720 ? settings.LookbackHours : 24;
        LookbackMinutes = Math.Clamp(settings.LookbackMinutes, 0, 59);
        var rangeStart = settings.RangeStartLocal ?? DateTime.Today;
        var rangeEnd = settings.RangeEndLocal ?? DateTime.Now;
        RangeStartDate = rangeStart.Date;
        RangeStartTimeText = rangeStart.ToString("HH:mm", CultureInfo.InvariantCulture);
        RangeEndDate = rangeEnd.Date;
        RangeEndTimeText = rangeEnd.ToString("HH:mm", CultureInfo.InvariantCulture);

        RefreshCredentialState();

        GoSearchCommand = new RelayCommand(() => Page = AppPage.Search);
        GoServersCommand = new RelayCommand(() => Page = AppPage.Servers);
        GoCredentialsCommand = new RelayCommand(() => Page = AppPage.Credentials);

        ScanCommand = new AsyncCommand(ScanAsync, () => !IsBusy && Servers.Any(s => s.Enabled));
        CancelCommand = new RelayCommand(Cancel, () => IsBusy);
        AddServerCommand = new RelayCommand(AddServer);
        RemoveServerCommand = new RelayCommand(p => RemoveServer(p as AdServer), p => p is AdServer || SelectedServer != null);
        ToggleServerCommand = new RelayCommand(_ => PersistSettings());
        SaveCredentialCommand = new RelayCommand(EditCredential);
        DeleteCredentialCommand = new RelayCommand(DeleteCredential, () => HasSavedCredential);
        ExportCsvCommand = new RelayCommand(ExportCsv, () => Result?.Events.Count > 0);
        ExportMarkdownCommand = new RelayCommand(ExportMarkdown, () => Result != null);
    }

    public ObservableCollection<AdServer> Servers { get; } = new();
    public ObservableCollection<LockoutEvent> Events { get; } = new();

    public AppPage Page
    {
        get => _page;
        set
        {
            if (Set(ref _page, value))
            {
                Raise(nameof(IsSearchPage));
                Raise(nameof(IsServersPage));
                Raise(nameof(IsCredentialsPage));
            }
        }
    }

    public bool IsSearchPage => Page == AppPage.Search;
    public bool IsServersPage => Page == AppPage.Servers;
    public bool IsCredentialsPage => Page == AppPage.Credentials;

    public string AccountQuery
    {
        get => _accountQuery;
        set => Set(ref _accountQuery, value);
    }

    public EventTimeMode TimeMode
    {
        get => _timeMode;
        set
        {
            if (Set(ref _timeMode, value))
            {
                Raise(nameof(IsLookbackTime));
                Raise(nameof(IsRangeTime));
                PersistSettings();
            }
        }
    }

    public bool IsLookbackTime => TimeMode == EventTimeMode.Lookback;
    public bool IsRangeTime => TimeMode == EventTimeMode.Range;

    public int LookbackHours
    {
        get => _lookbackHours;
        set
        {
            if (Set(ref _lookbackHours, Math.Clamp(value, 0, 720)))
                PersistSettings();
        }
    }

    public int LookbackMinutes
    {
        get => _lookbackMinutes;
        set
        {
            if (Set(ref _lookbackMinutes, Math.Clamp(value, 0, 59)))
                PersistSettings();
        }
    }

    public DateTime? RangeStartDate
    {
        get => _rangeStartDate;
        set
        {
            if (Set(ref _rangeStartDate, value))
                PersistSettings();
        }
    }

    public string RangeStartTimeText
    {
        get => _rangeStartTimeText;
        set
        {
            if (Set(ref _rangeStartTimeText, value))
                PersistSettings();
        }
    }

    public DateTime? RangeEndDate
    {
        get => _rangeEndDate;
        set
        {
            if (Set(ref _rangeEndDate, value))
                PersistSettings();
        }
    }

    public string RangeEndTimeText
    {
        get => _rangeEndTimeText;
        set
        {
            if (Set(ref _rangeEndTimeText, value))
                PersistSettings();
        }
    }

    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (Set(ref _isBusy, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    public ScanResult? Result
    {
        get => _result;
        private set
        {
            if (Set(ref _result, value))
            {
                Raise(nameof(HasResult));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool HasResult => Result != null;

    public LockoutEvent? SelectedEvent
    {
        get => _selectedEvent;
        set => Set(ref _selectedEvent, value);
    }

    public string SavedUserDisplay
    {
        get => _savedUserDisplay;
        private set => Set(ref _savedUserDisplay, value);
    }

    public bool HasSavedCredential
    {
        get => _hasSavedCredential;
        private set
        {
            if (Set(ref _hasSavedCredential, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    public string NewServerHost
    {
        get => _newServerHost;
        set => Set(ref _newServerHost, value);
    }

    public string NewServerName
    {
        get => _newServerName;
        set => Set(ref _newServerName, value);
    }

    public AdServer? SelectedServer
    {
        get => _selectedServer;
        set
        {
            if (Set(ref _selectedServer, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    public ICommand GoSearchCommand { get; }
    public ICommand GoServersCommand { get; }
    public ICommand GoCredentialsCommand { get; }
    public ICommand ScanCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand AddServerCommand { get; }
    public ICommand RemoveServerCommand { get; }
    public ICommand ToggleServerCommand { get; }
    public ICommand SaveCredentialCommand { get; }
    public ICommand DeleteCredentialCommand { get; }
    public ICommand ExportCsvCommand { get; }
    public ICommand ExportMarkdownCommand { get; }

    private EventTimeSettings BuildTimeSettings() => new()
    {
        Mode = TimeMode,
        LookbackHours = LookbackHours,
        LookbackMinutes = LookbackMinutes,
        RangeStartLocal = CombineLocal(RangeStartDate, RangeStartTimeText),
        RangeEndLocal = CombineLocal(RangeEndDate, RangeEndTimeText),
    };

    private static DateTime CombineLocal(DateTime? date, string timeText)
    {
        var d = date ?? DateTime.Today;
        if (!TimeSpan.TryParse(timeText, CultureInfo.InvariantCulture, out var ts)
            && !TimeSpan.TryParse(timeText, out ts))
            ts = TimeSpan.Zero;
        return d.Date + ts;
    }

    private async Task ScanAsync()
    {
        Cancel();
        _cts = new CancellationTokenSource();
        IsBusy = true;
        Status = "Taranıyor…";
        Events.Clear();
        Result = null;
        SelectedEvent = null;

        SavedCredential? cred = null;
        try
        {
            cred = _credStore.Load();
            var time = BuildTimeSettings();
            var progress = new Progress<ScanProgress>(p =>
                Status = $"{p.Server} — {p.Phase}" + (string.IsNullOrEmpty(p.Detail) ? "" : $" ({p.Detail})"));

            var result = await _scanner.ScanAsync(
                Servers.ToList(),
                cred,
                string.IsNullOrWhiteSpace(AccountQuery) ? null : AccountQuery,
                time,
                progress,
                _cts.Token).ConfigureAwait(true);

            foreach (var e in result.Events) Events.Add(e);
            Result = result;
            SelectedEvent = Events.FirstOrDefault();

            Status = $"{Events.Count} olay";
            if (result.Warnings.Count > 0)
                Status += " · " + string.Join(" · ", result.Warnings.Take(3));
        }
        catch (OperationCanceledException)
        {
            Status = "İptal edildi.";
        }
        catch (Exception ex)
        {
            Status = "";
            Dialogs.Info("Hata", LfErrors.ToTurkish(ex), error: true);
        }
        finally
        {
            cred?.Dispose();
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    public void Cancel()
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
    }

    private void AddServer()
    {
        var host = NewServerHost.Trim();
        if (string.IsNullOrWhiteSpace(host))
        {
            Dialogs.Info("Sunucu", "DC FQDN veya IP girin.");
            return;
        }
        if (Servers.Any(s => s.Host.Equals(host, StringComparison.OrdinalIgnoreCase)))
        {
            Dialogs.Info("Sunucu", "Bu sunucu zaten listede.");
            return;
        }
        Servers.Add(new AdServer
        {
            Host = host,
            DisplayName = string.IsNullOrWhiteSpace(NewServerName) ? host : NewServerName.Trim(),
            Enabled = true,
        });
        NewServerHost = "";
        NewServerName = "";
        PersistSettings();
    }

    private void RemoveServer(AdServer? server)
    {
        server ??= SelectedServer;
        if (server == null) return;
        if (!Dialogs.Confirm("Sunucuyu kaldır", $"{server.Host} listeden kaldırılsın mı?", "Kaldır", danger: true))
            return;
        Servers.Remove(server);
        if (ReferenceEquals(SelectedServer, server)) SelectedServer = null;
        PersistSettings();
    }

    private void PersistSettings()
    {
        var settings = new AppSettings { Servers = Servers.ToList() };
        BuildTimeSettings().ApplyTo(settings);
        _settingsStore.Save(settings);
    }

    private void EditCredential()
    {
        var action = Dialogs.EditCredential(SavedUserDisplay is { Length: > 0 } ? SavedUserDisplay : null, HasSavedCredential, out var user, out var pwd);
        try
        {
            if (action == Dialogs.CredentialAction.Save)
            {
                _credStore.Save(user, pwd);
                RefreshCredentialState();
                Status = "Kimlik bilgisi kaydedildi.";
            }
            else if (action == Dialogs.CredentialAction.Delete)
            {
                _credStore.Delete();
                RefreshCredentialState();
                Status = "Kimlik bilgisi silindi.";
            }
        }
        finally
        {
            pwd?.Dispose();
        }
    }

    private void DeleteCredential()
    {
        if (!Dialogs.Confirm("Kimlik bilgisini sil", "Kayıtlı kullanıcı adı ve parola bu bilgisayardan silinsin mi?", "Sil", danger: true))
            return;
        _credStore.Delete();
        RefreshCredentialState();
        Status = "Kimlik bilgisi silindi.";
    }

    private void RefreshCredentialState()
    {
        HasSavedCredential = _credStore.Exists;
        SavedUserDisplay = _credStore.LoadUserName() ?? "";
    }

    private void ExportCsv()
    {
        if (Result == null) return;
        var dlg = new SaveFileDialog
        {
            Filter = "CSV|*.csv",
            FileName = $"lockout-{DateTime.Now:yyyyMMdd-HHmm}.csv",
        };
        if (dlg.ShowDialog() != true) return;
        Export.WriteCsv(Result, dlg.FileName);
        Status = "CSV kaydedildi.";
    }

    private void ExportMarkdown()
    {
        if (Result == null) return;
        var dlg = new SaveFileDialog
        {
            Filter = "Markdown|*.md",
            FileName = $"lockout-{DateTime.Now:yyyyMMdd-HHmm}.md",
        };
        if (dlg.ShowDialog() != true) return;
        Export.WriteMarkdown(Result, dlg.FileName);
        Status = "Markdown kaydedildi.";
    }
}