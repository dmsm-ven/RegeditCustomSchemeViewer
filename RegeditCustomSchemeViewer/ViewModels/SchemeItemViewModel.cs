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
    public bool IsManual { get; }
    public ImageSource? Icon { get; }

    [ObservableProperty]
    private DateTime? lastModifiedUtc;
}
