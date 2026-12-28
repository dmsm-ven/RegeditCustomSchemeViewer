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

    public async Task<bool> ConfirmDeleteAsync(int count)
    {
        var dialog = new Wpf.Ui.Controls.MessageBox
        {
            Owner = Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Title = "Подтверждение удаления",
            Content = $"Удалить выбранные элементы из списка ({count})? Записи в реестре Windows не изменяются.",
            PrimaryButtonText = "Удалить",
            SecondaryButtonText = "Отмена",
            IsCloseButtonEnabled = false
        };

        return await dialog.ShowDialogAsync() == Wpf.Ui.Controls.MessageBoxResult.Primary;
    }

    public async Task ShowMessageAsync(string message, string title)
    {
        var dialog = new MessageBox
        {
            Owner = Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Title = title,
            Content = message,
            PrimaryButtonText = "OK",
            IsCloseButtonEnabled = false
        };

        await dialog.ShowDialogAsync();
    }
}
