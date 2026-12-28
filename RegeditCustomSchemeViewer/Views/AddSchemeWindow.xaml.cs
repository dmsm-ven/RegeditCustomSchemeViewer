using System.Windows;
using Microsoft.Win32;
using RegeditCustomSchemeViewer.Models;

namespace RegeditCustomSchemeViewer.Views;

public partial class AddSchemeWindow : Window
{
    public RegisteredScheme? Result { get; private set; }

    public AddSchemeWindow()
    {
        InitializeComponent();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
            PathTextBox.Text = dialog.FileName;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        Result = new RegisteredScheme
        {
            Scheme = SchemeTextBox.Text.Trim(),
            DisplayName = NameTextBox.Text.Trim(),
            ExecutablePath = PathTextBox.Text.Trim(),
            Command = $"\\"{PathTextBox.Text.Trim()}\\" \\"%1\\"",
            IsManual = true
        };
        DialogResult = true;
    }
}
