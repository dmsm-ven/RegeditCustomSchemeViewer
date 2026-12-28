using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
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
    private string busyText = "Загрузка сохранённого списка...";

    [ObservableProperty]
    private string lastScanText = "Сканирование ещё не выполнялось.";

    [ObservableProperty]
    private string sortMode = "A-Z";

    [ObservableProperty]
    private string viewMode = "Cards";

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
            BusyText = "Загрузка сохранённого списка...";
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
            StatusText = $"Загружено из SQLite: {Schemes.Count}.";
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
            BusyText = "Выполняется повторная проверка реестра...";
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

            StatusText = $"Найдено схем: {Schemes.Count}. Список сохранён в SQLite.";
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

    [RelayCommand]
    private async Task OpenRegistryAsync(SchemeItemViewModel? item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.Scheme))
            return;

        string relativePath = $@"Software\Classes\{item.Scheme}";
        (RegistryHive Hive, RegistryView View, string KeyPath)? registration = null;
        RegistryView[] views = Environment.Is64BitOperatingSystem
            ? [RegistryView.Registry64, RegistryView.Registry32]
            : [RegistryView.Default];

        foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (RegistryView view in views)
            {
                try
                {
                    using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using RegistryKey? key = baseKey.OpenSubKey(relativePath);
                    if (key is null ||
                        !key.GetValueNames().Contains("URL Protocol", StringComparer.OrdinalIgnoreCase))
                        continue;

                    string hiveName = hive == RegistryHive.CurrentUser
                        ? "HKEY_CURRENT_USER"
                        : "HKEY_LOCAL_MACHINE";
                    registration = (hive, view, $@"{hiveName}\{relativePath}");
                    break;
                }
                catch (UnauthorizedAccessException)
                {
                    // Continue with the next registry hive/view.
                }
                catch (System.Security.SecurityException)
                {
                    // Continue with the next registry hive/view.
                }
            }

            if (registration is not null)
                break;
        }

        if (registration is null)
        {
            StatusText = "Запись протокола не найдена в реестре. Возможно, эта запись добавлена вручную.";
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(registration.Value.KeyPath);
            Process.Start(new ProcessStartInfo("regedit.exe") { UseShellExecute = true });
            StatusText = $"Путь реестра скопирован: {registration.Value.KeyPath}";
        }
        catch (Exception ex) when (ex is IOException
                                   or UnauthorizedAccessException
                                   or System.ComponentModel.Win32Exception
                                   or InvalidOperationException
                                   or System.Runtime.InteropServices.ExternalException)
        {
            StatusText = $"Не удалось открыть Regedit или скопировать путь: {ex.Message}";
        }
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
            item.IsMissing = true;
            item.ModifiedText = "Изменён: —";

            if (!string.IsNullOrWhiteSpace(item.ExecutablePath) && File.Exists(item.ExecutablePath))
            {
                item.IsMissing = false;
                try
                {
                    item.LastModifiedUtc = File.GetLastWriteTimeUtc(item.ExecutablePath);

                    DateTime localModified = item.LastModifiedUtc.Value.ToLocalTime();
                    int days = Math.Max(0, (DateTime.Today - localModified.Date).Days);
                    string age = days switch
                    {
                        0 => "сегодня",
                        1 => "1 день назад",
                        _ => $"{days} дн. назад"
                    };
                    item.ModifiedText = $"Изменён: {localModified:dd.MM.yyyy HH:mm} ({age})";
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
