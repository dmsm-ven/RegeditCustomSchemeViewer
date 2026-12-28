using System.Windows.Controls;
using RegeditCustomSchemeViewer.ViewModels;
using Wpf.Ui.Controls;

namespace RegeditCustomSchemeViewer.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void CardActionsButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not Button button || button.ContextMenu is not { } menu)
            return;

        menu.PlacementTarget = button;
        menu.IsOpen = true;
    }
}
