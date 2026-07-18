using System.IO;
using System.Net.Http;
using System.Windows;
using A2Ray.App.ViewModels;
using A2Ray.App.Windows;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Subscriptions;
using Application = System.Windows.Application;

namespace A2Ray.App;

public partial class App : Application
{
    private HttpClient? _httpClient;
    private IProxyCoreRunner? _proxyCoreRunner;
    private TrayNotifier? _trayNotifier;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "A2Ray");
        var store = new JsonStateStore(Path.Combine(appData, "state.json"));
        _proxyCoreRunner = new ProxyCoreProcessRunner(
            Path.Combine(appData, "cores", "xray.exe"),
            Path.Combine(appData, "runtime", "config.json"));
        _httpClient = new HttpClient();
        _trayNotifier = new TrayNotifier();
        var registry = new RegistryGateway();
        var viewModel = new MainViewModel(
            store,
            new SubscriptionService(_httpClient),
            _proxyCoreRunner,
            new SystemProxyManager(registry),
            new StartupManager(registry),
            _trayNotifier);

        try
        {
            await viewModel.InitializeAsync(CancellationToken.None);
        }
        catch
        {
            viewModel.StatusText = "加载已保存状态失败，已使用默认设置";
        }

        var window = new MainWindow(viewModel);
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _proxyCoreRunner?.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch
        {
            // Shutdown cleanup is best-effort; remaining resources still need disposal.
        }
        finally
        {
            try
            {
                _trayNotifier?.Dispose();
            }
            catch
            {
                // Continue releasing the remaining app-owned resources.
            }

            try
            {
                _httpClient?.Dispose();
            }
            catch
            {
                // Application shutdown must still complete.
            }

            base.OnExit(e);
        }
    }
}
