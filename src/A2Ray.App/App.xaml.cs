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
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "A2Ray");
        var store = new JsonStateStore(Path.Combine(appData, "state.json"));
        var coreRunner = new ProxyCoreProcessRunner(
            Path.Combine(appData, "cores", "xray.exe"),
            Path.Combine(appData, "runtime", "config.json"));
        var registry = new RegistryGateway();
        var viewModel = new MainViewModel(
            store,
            new SubscriptionService(new HttpClient()),
            coreRunner,
            new SystemProxyManager(registry),
            new StartupManager(registry),
            new TrayNotifier());

        var window = new MainWindow(viewModel);
        window.Show();
    }
}
