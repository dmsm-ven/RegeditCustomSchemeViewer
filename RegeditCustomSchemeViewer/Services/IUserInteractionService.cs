using RegeditCustomSchemeViewer.Models;

namespace RegeditCustomSchemeViewer.Services;

public interface IUserInteractionService
{
    RegisteredScheme? ShowAddSchemeDialog();
    bool ConfirmDelete(int count);
    void ShowMessage(string message, string title);
}
