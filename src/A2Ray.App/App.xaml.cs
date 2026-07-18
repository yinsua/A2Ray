using System.IO;
using System.Net.Http;
using System.Windows;
using A2Ray.App.ViewModels;
using A2Ray.App.Windows;
using A2Ray.Core.Health;
using A2Ray.Core.Geo;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Selection;
using A2Ray.Core.Subscriptions;
using Application = System.Windows.Application;

namespace A2Ray.App;

public partial class App : Application
{
    private HttpClient? _httpClient;
    private TrayNotifier? _trayNotifier;
    private MainViewModel? _viewModel;
    private System.Windows.Threading.DispatcherTimer? _healthTimer;
    private readonly CancellationTokenSource _lifetime = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "A2Ray");
        var store = new JsonStateStore(Path.Combine(appData, "state.json"));
        var proxyCoreRunner = new ProxyCoreProcessRunner(
            Path.Combine(appData, "cores", "xray.exe"),
            Path.Combine(appData, "runtime", "config.json"));
        _httpClient = new HttpClient();
        _trayNotifier = new TrayNotifier();
        var registry = new RegistryGateway();
        var runtimeMonitor = new RuntimeMonitor(
            new HealthCheckService(new HttpHealthProbe(_httpClient)),
            new FailoverCoordinator(),
            proxyCoreRunner);
        var viewModel = new MainViewModel(
            store,
            new SubscriptionService(
                _httpClient,
                new GeoLocationCache(new HttpGeoLookupService(
                    _httpClient,
                    ip => new Uri($"https://ipapi.co/{Uri.EscapeDataString(ip)}/json/"))),
                new DnsHostResolver()),
            proxyCoreRunner,
            runtimeMonitor,
            new SystemProxyManager(registry),
            new StartupManager(registry),
            _trayNotifier,
            _lifetime.Token);
        _viewModel = viewModel;

        try
        {
            await viewModel.InitializeAsync(_lifetime.Token);
        }
        catch
        {
            viewModel.StatusText = "加载已保存状态失败，已使用默认设置";
        }

        var window = new MainWindow(viewModel);
        window.Show();
        _healthTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = viewModel.CurrentHealthInterval
        };
        viewModel.HealthIntervalChanged += (_, _) => _healthTimer.Interval = viewModel.CurrentHealthInterval;
        _healthTimer.Tick += async (_, _) =>
        {
            try
            {
                await viewModel.RunHealthMonitorOnceAsync(_lifetime.Token);
            }
            catch
            {
                viewModel.StatusText = "健康检查失败，请稍后重试";
            }
        };
        _healthTimer.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _healthTimer?.Stop();
            _lifetime.Cancel();
            if (_viewModel is not null)
            {
                using var shutdownTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                _viewModel.ShutdownAsync(shutdownTimeout.Token).ConfigureAwait(false).GetAwaiter().GetResult();
            }
        }
        catch
        {
            // Shutdown cleanup is best-effort; remaining resources still need disposal.
        }
        finally
        {
            try
            {
                _lifetime.Dispose();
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

    private sealed class HttpHealthProbe : IHealthProbe
    {
        private readonly HttpClient _httpClient;

        public HttpHealthProbe(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<HealthCheckResult> CheckAsync(
            Uri target,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);

            try
            {
                using var response = await _httpClient.GetAsync(target, timeoutSource.Token).ConfigureAwait(false);
                return new HealthCheckResult(response.IsSuccessStatusCode, target, response.IsSuccessStatusCode ? "OK" : "HTTP failed");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new HealthCheckResult(false, target, "Timed out");
            }
            catch (HttpRequestException)
            {
                return new HealthCheckResult(false, target, "Request failed");
            }
        }
    }
}
