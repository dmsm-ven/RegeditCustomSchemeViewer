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
}
