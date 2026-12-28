using RegeditCustomSchemeViewer.Models;

namespace RegeditCustomSchemeViewer.Services;

public interface IRegistrySchemeScanner
{
    Task<IReadOnlyList<RegisteredScheme>> ScanAsync(CancellationToken cancellationToken = default);
}
