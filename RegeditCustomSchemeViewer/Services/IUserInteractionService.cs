using RegeditCustomSchemeViewer.Models;

namespace RegeditCustomSchemeViewer.Services;

public interface IUserInteractionService
{
    RegisteredScheme? ShowAddSchemeDialog();
    Task<bool> ConfirmDeleteAsync(int count);
    Task ShowMessageAsync(string message, string title);
}
