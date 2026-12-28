using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RegeditCustomSchemeViewer.Data;
using RegeditCustomSchemeViewer.Services;
using RegeditCustomSchemeViewer.ViewModels;
using RegeditCustomSchemeViewer.Views;

namespace RegeditCustomSchemeViewer;

public partial class App : Application
{
    private const string MutexName = "RegeditCustomSchemeViewer.SingleInstance";
    private Mutex? _mutex;
    private bool _ownsMutex;
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        string appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RegeditCustomSchemeViewer");
        Directory.CreateDirectory(appDataPath);

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                services.AddSingleton(new SqliteConnectionFactory(Path.Combine(appDataPath, "schemes.db")));
                services.AddSingleton<SchemeRepository>();
                services.AddSingleton<IRegistrySchemeScanner, RegistrySchemeScanner>();
                services.AddSingleton<IIconService, IconService>();
                services.AddSingleton<IUserInteractionService, UserInteractionService>();
                services.AddSingleton<MainViewModel>();
                services.AddSingleton<MainWindow>();
            })
            .Build();

        await _host.StartAsync();
        await _host.Services.GetRequiredService<SchemeRepository>().InitializeAsync();
        MainWindow = _host.Services.GetRequiredService<MainWindow>();
        MainWindow.Show();
        await _host.Services.GetRequiredService<MainViewModel>().InitializeAsync();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        if (_ownsMutex)
            _mutex?.ReleaseMutex();

        _mutex?.Dispose();
        base.OnExit(e);
    }
}
