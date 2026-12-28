namespace RegeditCustomSchemeViewer.Models;

public sealed class RegisteredScheme
{
    public string Scheme { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Command { get; init; } = string.Empty;
    public string? ExecutablePath { get; init; }
    public bool IsManual { get; init; }
    public DateTime? LastModifiedUtc { get; set; }
}
