using System.Collections.ObjectModel;
using System.Windows.Input;
using Crypton.App.Mvvm;
using Crypton.App.Services;
using Crypton.LockoutFinder.Core;
using Microsoft.Win32;

namespace Crypton.App.ViewModels;

public enum AppPage { Search, Servers, Credentials }

public sealed class MainViewModel : ObservableObject
{
    private readonly string _dataDir;
    private readonly SettingsStore _settingsStore;
    private readonly CredentialStore _credStore;
    private readonly LockoutScanner _scanner = new();
    private CancellationTokenSource? _cts;

    private AppPage _page = AppPage.Search;
    private bool _settingsExpanded = true;
    private string _accountQuery = "";
    private int _lookbackHours = 24;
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
        _dataDir = dataDir;
        Directory.CreateDirectory(dataDir);
        _settingsStore = new SettingsStore(dataDir);
        _credStore = new CredentialStore(dataDir);

        var settings = _settingsStore.Load();
        foreach (var s in settings.Servers)
            Servers.Add(s);
        LookbackHours = settings.LookbackHours is >= 1 and <= 720 ? settings.LookbackHours : 24;
        RefreshCredentialState();

        GoSearchCommand = new RelayCommand(() => Page = AppPage.Search);
        GoServersCommand = new RelayCommand(() => { SettingsExpanded = true; Page = AppPage.Servers; });
        GoCredentialsCommand = new RelayCommand(() => { SettingsExpanded = true; Page = AppPage.Credentials; });
        ToggleSettingsCommand = new RelayCommand(() => SettingsExpanded = !SettingsExpanded);

        ScanCommand = new AsyncCommand(ScanAsync, () => !IsBusy && Servers.Any(s => s.Enabled));
        CancelCommand = new RelayCommand(Cancel, () => IsBusy);
        AddServerCommand = new RelayCommand(AddServer);
        RemoveServerCommand = new RelayCommand(RemoveServer, () => SelectedServer != null);
        ToggleServerCommand = new RelayCommand(_ => PersistServers());
        SaveCredentialCommand = new RelayCommand(EditCredential);
        DeleteCredentialCommand = new RelayCommand(DeleteCredential, () => HasSavedCredential);
        ExportCsvCommand = new RelayCommand(ExportCsv, () => Result?.Events.Count > 0);
        ExportMarkdownCommand = new RelayCommand(ExportMarkdown, () => Result != null);
    }

    public ObservableCollection<AdServer> Servers { get; } = new();
    public ObservableCollection<LockoutEvent> Events { get; } = new();
    public ObservableCollection<AccountLockStatus> Accounts { get; } = new();
    public ObservableCollection<string> Warnings { get; } = new();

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

    public bool SettingsExpanded
    {
        get => _settingsExpanded;
        set => Set(ref _settingsExpanded, value);
    }

    public string AccountQuery
    {
        get => _accountQuery;
        set => Set(ref _accountQuery, value);
    }

    public int LookbackHours
    {
        get => _lookbackHours;
        set
        {
            if (Set(ref _lookbackHours, Math.Clamp(value, 1, 720)))
                PersistServers();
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
    public ICommand ToggleSettingsCommand { get; }
    public ICommand ScanCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand AddServerCommand { get; }
    public ICommand RemoveServerCommand { get; }
    public ICommand ToggleServerCommand { get; }
    public ICommand SaveCredentialCommand { get; }
    public ICommand DeleteCredentialCommand { get; }
    public ICommand ExportCsvCommand { get; }
    public ICommand ExportMarkdownCommand { get; }

    private async Task ScanAsync()
    {
        Cancel();
        _cts = new CancellationTokenSource();
        IsBusy = true;
        Status = "Taranıyor…";
        Events.Clear();
        Accounts.Clear();
        Warnings.Clear();
        Result = null;
        SelectedEvent = null;

        SavedCredential? cred = null;
        try
        {
            cred = _credStore.Load();
            var progress = new Progress<ScanProgress>(p =>
                Status = $"{p.Server} — {p.Phase}" + (string.IsNullOrEmpty(p.Detail) ? "" : $" ({p.Detail})"));

            var result = await _scanner.ScanAsync(
                Servers.ToList(),
                cred,
                string.IsNullOrWhiteSpace(AccountQuery) ? null : AccountQuery,
                LookbackHours,
                progress,
                _cts.Token).ConfigureAwait(true);

            foreach (var e in result.Events) Events.Add(e);
            foreach (var a in result.Accounts) Accounts.Add(a);
            foreach (var w in result.Warnings) Warnings.Add(w);
            Result = result;
            SelectedEvent = Events.FirstOrDefault();
            Status = $"{Events.Count} olay, {Accounts.Count} hesap" +
                     (Warnings.Count > 0 ? $", {Warnings.Count} uyarı" : "");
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
        PersistServers();
    }

    private void RemoveServer()
    {
        if (SelectedServer == null) return;
        if (!Dialogs.Confirm("Sunucuyu kaldır", $"{SelectedServer.Host} listeden kaldırılsın mı?", "Kaldır", danger: true))
            return;
        Servers.Remove(SelectedServer);
        SelectedServer = null;
        PersistServers();
    }

    private void PersistServers()
    {
        _settingsStore.Save(new AppSettings
        {
            Servers = Servers.ToList(),
            LookbackHours = LookbackHours,
        });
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
