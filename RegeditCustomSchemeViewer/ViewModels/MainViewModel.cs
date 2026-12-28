using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RegeditCustomSchemeViewer.Data;
using RegeditCustomSchemeViewer.Models;
using RegeditCustomSchemeViewer.Services;

namespace RegeditCustomSchemeViewer.ViewModels;

public partial class MainViewModel(
    IRegistrySchemeScanner scanner,
    SchemeRepository repository,
    IIconService iconService,
    IUserInteractionService interactionService) : ObservableObject
{
    private static readonly Regex SchemePattern = new(@"^[A-Za-z][A-Za-z0-9+.-]{0,127}$", RegexOptions.Compiled);

    public ObservableCollection<SchemeItemViewModel> Schemes { get; } = [];
    public ICollectionView SortedSchemes => CollectionViewSource.GetDefaultView(Schemes);

    [ObservableProperty]
    private string statusText = "Загрузка сохранённого списка...";

    [ObservableProperty]
    private string lastScanText = "Сканирование ещё не выполнялось.";

    [ObservableProperty]
    private string sortMode = "A-Z";

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private double progressValue;

    public async Task InitializeAsync()
    {
        if (IsBusy)
            return;

        try
        {
            IsBusy = true;
            ProgressValue = 0;
            IReadOnlyList<RegisteredScheme> cached = await repository.GetCachedAsync();
            IReadOnlyList<RegisteredScheme> manual = await repository.GetManualAsync();
            HashSet<string> hidden = await repository.GetHiddenAsync();
            DateTimeOffset? lastScan = await repository.GetLastScanAtAsync();

            var merged = cached
                .Where(x => !hidden.Contains(x.Scheme))
                .ToDictionary(x => x.Scheme, StringComparer.OrdinalIgnoreCase);
            foreach (RegisteredScheme item in manual)
                merged[item.Scheme] = item;

            ReplaceSchemes(merged.Values);
            UpdateLastScanText(lastScan);

            await RefreshExecutableDatesAsync();
            StatusText = $"Загружено из SQLite: {Schemes.Count} (вручную: {manual.Count}).";
        }
        catch (Exception ex)
        {
            StatusText = "Не удалось загрузить сохранённый список.";
            await interactionService.ShowMessageAsync(ex.Message, "Ошибка загрузки");
        }
        finally
        {
            IsBusy = false;
            ProgressValue = 0;
        }
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (IsBusy)
            return;

        try
        {
            IsBusy = true;
            ProgressValue = 0;
            StatusText = "Сканирование реестра...";
            IReadOnlyList<RegisteredScheme> detected = await scanner.ScanAsync();
            await repository.SaveScanAsync(detected, DateTimeOffset.Now);

            IReadOnlyList<RegisteredScheme> manual = await repository.GetManualAsync();
            HashSet<string> hidden = await repository.GetHiddenAsync();
            var merged = detected
                .Where(x => !hidden.Contains(x.Scheme))
                .ToDictionary(x => x.Scheme, StringComparer.OrdinalIgnoreCase);

            foreach (RegisteredScheme item in manual)
                merged[item.Scheme] = item;

            ReplaceSchemes(merged.Values);
            UpdateLastScanText(DateTimeOffset.Now);
            await RefreshExecutableDatesAsync();

            StatusText = $"Найдено схем: {Schemes.Count} (в реестре: {detected.Count}, вручную: {manual.Count}). Сохранено в SQLite.";
        }
        catch (Exception ex)
        {
            StatusText = "Ошибка сканирования.";
            await interactionService.ShowMessageAsync(ex.Message, "Ошибка");
        }
        finally
        {
            IsBusy = false;
            ProgressValue = 0;
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        RegisteredScheme? item = interactionService.ShowAddSchemeDialog();
        if (item is null)
            return;

        if (!SchemePattern.IsMatch(item.Scheme))
        {
            await interactionService.ShowMessageAsync("Некорректное имя протокола. Допустимый формат: scheme, например myapp или web+demo.", "Проверка данных");
            return;
        }

        if (string.IsNullOrWhiteSpace(item.DisplayName) || string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            await interactionService.ShowMessageAsync("Укажи название и путь к EXE-файлу.", "Проверка данных");
            return;
        }

        if (!File.Exists(item.ExecutablePath))
        {
            await interactionService.ShowMessageAsync("Указанный EXE-файл не найден.", "Проверка данных");
            return;
        }

        await repository.AddManualAsync(item.Scheme, item.DisplayName, item.ExecutablePath);
        await ScanAsync();
    }

    [RelayCommand]
    private async Task RevealAsync(SchemeItemViewModel? item)
    {
        if (item?.ExecutablePath is not { Length: > 0 } path)
        {
            await interactionService.ShowMessageAsync("Путь к исполняемому файлу не определён.", "Проводник");
            return;
        }

        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"")
            {
                UseShellExecute = true
            });
            return;
        }

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
            Process.Start(new ProcessStartInfo("explorer.exe", directory) { UseShellExecute = true });
        else
            await interactionService.ShowMessageAsync("Файл и его папка не найдены.", "Проводник");
    }

    partial void OnSortModeChanged(string value)
    {
        SortedSchemes.SortDescriptions.Clear();
        SortedSchemes.Filter = value == "Missing"
            ? item => item is SchemeItemViewModel scheme && scheme.IsMissing
            : null;

        switch (value)
        {
            case "Z-A":
                SortedSchemes.SortDescriptions.Add(
                    new SortDescription(nameof(SchemeItemViewModel.Scheme), ListSortDirection.Descending));
                break;
            case "ModifiedNewest":
                SortedSchemes.SortDescriptions.Add(
                    new SortDescription(nameof(SchemeItemViewModel.LastModifiedUtc), ListSortDirection.Descending));
                SortedSchemes.SortDescriptions.Add(
                    new SortDescription(nameof(SchemeItemViewModel.Scheme), ListSortDirection.Ascending));
                break;
            case "ModifiedOldest":
                SortedSchemes.SortDescriptions.Add(
                    new SortDescription(nameof(SchemeItemViewModel.LastModifiedUtc), ListSortDirection.Ascending));
                SortedSchemes.SortDescriptions.Add(
                    new SortDescription(nameof(SchemeItemViewModel.Scheme), ListSortDirection.Ascending));
                break;
            default:
                SortedSchemes.SortDescriptions.Add(
                    new SortDescription(nameof(SchemeItemViewModel.Scheme), ListSortDirection.Ascending));
                break;
        }

        SortedSchemes.Refresh();
    }

    private void ReplaceSchemes(IEnumerable<RegisteredScheme> schemes)
    {
        Schemes.Clear();
        foreach (RegisteredScheme item in schemes)
            Schemes.Add(new SchemeItemViewModel(item, iconService.GetIcon(item.ExecutablePath)));

        OnSortModeChanged(SortMode);
    }

    private async Task RefreshExecutableDatesAsync()
    {
        SchemeItemViewModel[] items = Schemes.ToArray();
        int total = items.Length;
        StatusText = "Обновление дат EXE-файлов...";
        ProgressValue = 0;

        for (int index = 0; index < total; index++)
        {
            SchemeItemViewModel item = items[index];
            item.LastModifiedUtc = null;
            item.LastAccessUtc = null;
            item.IsMissing = true;
            item.AccessText = "Доступ: —";

            if (!string.IsNullOrWhiteSpace(item.ExecutablePath) && File.Exists(item.ExecutablePath))
            {
                item.IsMissing = false;
                try
                {
                    item.LastModifiedUtc = File.GetLastWriteTimeUtc(item.ExecutablePath);
                    item.LastAccessUtc = File.GetLastAccessTimeUtc(item.ExecutablePath);

                    DateTime localAccess = item.LastAccessUtc.Value.ToLocalTime();
                    int days = Math.Max(0, (DateTime.Today - localAccess.Date).Days);
                    string age = days switch
                    {
                        0 => "сегодня",
                        1 => "1 день назад",
                        _ => $"{days} дн. назад"
                    };
                    item.AccessText = $"Доступ: {localAccess:dd.MM.yyyy HH:mm} ({age})";
                }
                catch (IOException)
                {
                    item.IsMissing = true;
                }
                catch (UnauthorizedAccessException)
                {
                    item.IsMissing = true;
                }
            }

            ProgressValue = total == 0 ? 100 : (index + 1) * 100d / total;
            if (index % 8 == 0)
                await Task.Yield();
        }

        SortedSchemes.Refresh();
    }

    private void UpdateLastScanText(DateTimeOffset? scannedAt)
    {
        if (scannedAt is null)
        {
            LastScanText = "Сканирование ещё не выполнялось.";
            return;
        }

        DateTimeOffset local = scannedAt.Value.ToLocalTime();
        int days = Math.Max(0, (DateTimeOffset.Now.Date - local.Date).Days);
        string age = days switch
        {
            0 => "сегодня",
            1 => "1 день назад",
            _ => $"{days} дн. назад"
        };
        LastScanText = $"Последнее сканирование: {local:dd.MM.yyyy HH:mm} ({age})";
    }
}
