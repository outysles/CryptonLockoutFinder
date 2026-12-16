using System.Windows;
using Crypton.App.Mvvm;
using Crypton.App.Services;
using Crypton.App.ViewModels;
using Crypton.LockoutFinder.Core;

namespace Crypton.App;

public partial class App : Application
{
    private MainViewModel? _vm;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Dialogs.Info("Hata", LfErrors.ToTurkish(args.Exception), error: true);
        };
        AsyncCommand.ErrorHandler = ex => Dialogs.Info("Hata", LfErrors.ToTurkish(ex), error: true);

        _vm = new MainViewModel(AppPaths.DataDir());
        var window = new MainWindow { DataContext = _vm };
        MainWindow = window;
        window.Closing += (_, _) => _vm.Cancel();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        base.OnExit(e);
        Environment.Exit(e.ApplicationExitCode);
    }
}
