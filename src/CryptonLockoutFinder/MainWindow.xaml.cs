using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Crypton.App.ViewModels;
using Crypton.LockoutFinder.Core;

namespace Crypton.App;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.ContextMenu == null) return;
        btn.ContextMenu.PlacementTarget = btn;
        btn.ContextMenu.IsOpen = true;
    }

    private void ServerEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.ToggleServerCommand.Execute(null);
    }

    private void ServerRow_Click(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (sender is FrameworkElement fe && fe.Tag is AdServer server)
            vm.SelectedServer = server;
    }
}
