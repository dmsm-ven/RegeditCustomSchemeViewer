using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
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

    [ObservableProperty]
    private string statusText = "Нажмите «Сканировать реестр», чтобы найти URL-протоколы.";

    [ObservableProperty]
    private bool isBusy;

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (IsBusy)
            return;

        try
        {
            IsBusy = true;
            StatusText = "Сканирование реестра...";
            IReadOnlyList<RegisteredScheme> detected = await scanner.ScanAsync();
            IReadOnlyList<RegisteredScheme> manual = await repository.GetManualAsync();
            HashSet<string> hidden = await repository.GetHiddenAsync();

            var merged = detected
                .Where(x => !hidden.Contains(x.Scheme))
                .ToDictionary(x => x.Scheme, StringComparer.OrdinalIgnoreCase);

            foreach (RegisteredScheme item in manual)
                merged[item.Scheme] = item;

            Schemes.Clear();
            foreach (RegisteredScheme item in merged.Values.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase))
                Schemes.Add(new SchemeItemViewModel(item, iconService.GetIcon(item.ExecutablePath)));

            StatusText = $"Найдено схем: {Schemes.Count} (в реестре: {detected.Count}, вручную: {manual.Count}).";
        }
        catch (Exception ex)
        {
            StatusText = "Ошибка сканирования.";
            await interactionService.ShowMessageAsync(ex.Message, "Ошибка");
        }
        finally
        {
            IsBusy = false;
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
    private async Task DeleteSelectedAsync()
    {
        SchemeItemViewModel[] selected = Schemes.Where(x => x.IsSelected).ToArray();
        if (selected.Length == 0)
        {
            await interactionService.ShowMessageAsync("Сначала отметь элементы, которые нужно удалить.", "Удаление");
            return;
        }

        if (!await interactionService.ConfirmDeleteAsync(selected.Length))
            return;

        foreach (SchemeItemViewModel item in selected)
        {
            if (item.IsManual)
                await repository.RemoveManualAsync(item.Scheme);

            await repository.HideAsync(item.Scheme);
        }

        foreach (SchemeItemViewModel item in selected)
            Schemes.Remove(item);

        StatusText = $"Удалено из списка: {selected.Length}. Записи Windows Registry не изменялись.";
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
}
