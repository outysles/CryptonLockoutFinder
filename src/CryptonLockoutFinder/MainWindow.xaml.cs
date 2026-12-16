using System.Windows;
using Crypton.App.ViewModels;

namespace Crypton.App;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void ServerEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.ToggleServerCommand.Execute(null);
    }
}
