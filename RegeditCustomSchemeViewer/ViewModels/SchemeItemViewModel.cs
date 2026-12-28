using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using RegeditCustomSchemeViewer.Models;

namespace RegeditCustomSchemeViewer.ViewModels;

public partial class SchemeItemViewModel : ObservableObject
{
    public SchemeItemViewModel(RegisteredScheme scheme, ImageSource? icon)
    {
        Scheme = scheme.Scheme;
        DisplayName = scheme.DisplayName;
        Command = scheme.Command;
        ExecutablePath = scheme.ExecutablePath;
        IsManual = scheme.IsManual;
        Icon = icon;
        LastModifiedUtc = scheme.LastModifiedUtc;
    }

    public string Scheme { get; }
    public string DisplayName { get; }
    public string Command { get; }
    public string? ExecutablePath { get; }
    public string ParentFolderName => string.IsNullOrWhiteSpace(ExecutablePath)
        ? "—"
        : Path.GetFileName(Path.GetDirectoryName(ExecutablePath)) ?? "—";
    public bool IsManual { get; }
    public ImageSource? Icon { get; }

    [ObservableProperty]
    private DateTime? lastModifiedUtc;

    [ObservableProperty]
    private bool isMissing;

    [ObservableProperty]
    private string modifiedText = "Изменён: —";

    public double CardOpacity => IsMissing ? 0.7 : 1.0;

    partial void OnIsMissingChanged(bool value) => OnPropertyChanged(nameof(CardOpacity));
}
