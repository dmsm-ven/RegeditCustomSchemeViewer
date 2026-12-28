using System.Windows;
using RegeditCustomSchemeViewer.ViewModels;

namespace RegeditCustomSchemeViewer.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
