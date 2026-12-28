using System.Windows.Media;

namespace RegeditCustomSchemeViewer.Services;

public interface IIconService
{
    ImageSource? GetIcon(string? executablePath);
}
