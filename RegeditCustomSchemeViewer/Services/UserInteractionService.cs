using System.Windows;
using Microsoft.Win32;
using RegeditCustomSchemeViewer.Models;
using RegeditCustomSchemeViewer.Views;

namespace RegeditCustomSchemeViewer.Services;

public sealed class UserInteractionService : IUserInteractionService
{
    public RegisteredScheme? ShowAddSchemeDialog()
    {
        var dialog = new AddSchemeWindow { Owner = Application.Current.MainWindow };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    public bool ConfirmDelete(int count)
    {
        return MessageBox.Show(
            $"Удалить выбранные элементы из списка ({count})? Записи в реестре Windows не изменяются.",
            "Подтверждение удаления",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    public void ShowMessage(string message, string title)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
