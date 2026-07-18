using System.Net;
using A2Ray.App.ViewModels;
using A2Ray.App.Windows;
using A2Ray.Core.Geo;
using A2Ray.Core.Health;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Routing;
using A2Ray.Core.Selection;
using A2Ray.Core.Subscriptions;
using Xunit;

namespace A2Ray.App.Tests.ViewModels;

public sealed class MainViewModelTests
{
    private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

    [Fact]
    public async Task InitializeAsync_LoadsPersistedNodesAndSettings()
    {
        var store = CreateStore();
        var state = AppState.Empty with
        {
            Settings = AppSettings.Defaults with
            {
                StartWithWindows = true,
                Routing = AppSettings.Defaults.Routing with { Mode = RouteMode.Global },
                AllowedLocations = [new GeoLocation("JP", null, null)]
            },
            Nodes = [CreateNode()]
        };
        await store.SaveAsync(state, CancellationToken.None);
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var registry = new RecordingRegistry();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), registry, trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        Assert.Single(viewModel.Nodes);
        Assert.True(viewModel.Settings.StartWithWindows);
        Assert.Equal(RouteMode.Global, viewModel.Settings.RouteMode);
        Assert.Equal("JP", viewModel.Settings.AllowedLocationsText);
        Assert.Contains(registry.Writes, write => write.Name == "A2Ray");
    }

    [Fact]
    public async Task InitializeAsync_ReconnectsPersistedActiveNodeAndAppliesSystemProxy()
    {
        var store = CreateStore();
        var node = CreateNode();
        await store.SaveAsync(
            AppState.Empty with { Nodes = [node], ActiveNodeId = node.Id },
            CancellationToken.None);
        var runner = new RecordingCoreRunner();
        var registry = new RecordingRegistry();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, runner, registry, trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        Assert.Equal(node.Id, runner.StartedNodeId);
        Assert.Contains(registry.Writes, write =>
            write.SubKey == InternetSettingsKey && write.Name == "ProxyServer" && Equals(write.Value, "127.0.0.1:10809"));
    }

    [Fact]
    public async Task InitializeAsync_RestoresPersistedSubscriptionUrl()
    {
        var store = CreateStore();
        await store.SaveAsync(
            AppState.Empty with
            {
                Subscriptions =
                [
                    new Subscription("sub-1", "默认订阅", new Uri("https://example.com/sub"), null, "", 0)
                ]
            },
            CancellationToken.None);
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        Assert.Equal("https://example.com/sub", viewModel.SubscriptionUrl);
    }

    [Fact]
    public async Task InitializeAsync_RefreshesSubscriptionsWhenStartupUpdateIsEnabled()
    {
        var store = CreateStore();
        await store.SaveAsync(
            AppState.Empty with
            {
                Settings = AppSettings.Defaults with { UpdateSubscriptionsOnStart = true },
                Subscriptions =
                [
                    new Subscription("sub-1", "默认订阅", new Uri("https://example.com/sub"), null, "", 0)
                ]
            },
            CancellationToken.None);
        using var httpClient = new HttpClient(new ResponseHandler(CreateNode().RawLink));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        Assert.Equal("https://example.com/sub", viewModel.SubscriptionUrl);
        Assert.Single(viewModel.Nodes);
        Assert.Contains("订阅更新成功", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InitializeAsync_KeepsCachedNodesWhenStartupUpdateFailsAndFallbackEnabled()
    {
        var store = CreateStore();
        var cachedNode = CreateNode();
        await store.SaveAsync(
            AppState.Empty with
            {
                Settings = AppSettings.Defaults with { UpdateSubscriptionsOnStart = true },
                Subscriptions =
                [
                    new Subscription("sub-1", "默认订阅", new Uri("https://example.com/sub"), null, "", 0)
                ],
                Nodes = [cachedNode]
            },
            CancellationToken.None);
        using var httpClient = new HttpClient(new ThrowingHandler(new HttpRequestException("token=secret")));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        Assert.Single(viewModel.Nodes);
        Assert.Equal("node-1", viewModel.Nodes[0].Id);
        Assert.Contains("缓存", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InitializeAsync_PreservesCachedNodesForFailedSubscriptionWhenAnotherSucceeds()
    {
        var store = CreateStore();
        var goodSubscription = new Subscription("sub-good", "Good", new Uri("https://example.com/good"), null, "", 0);
        var badSubscription = new Subscription("sub-bad", "Bad", new Uri("https://example.com/bad"), null, "", 0);
        var oldGoodNode = CreateNode("old-good", "Old good") with { SubscriptionId = goodSubscription.Id };
        var cachedBadNode = CreateNode("cached-bad", "Cached bad") with { SubscriptionId = badSubscription.Id };
        await store.SaveAsync(
            AppState.Empty with
            {
                Settings = AppSettings.Defaults with { UpdateSubscriptionsOnStart = true },
                Subscriptions = [goodSubscription, badSubscription],
                Nodes = [oldGoodNode, cachedBadNode]
            },
            CancellationToken.None);
        using var httpClient = new HttpClient(new MappedResponseHandler(
            new Dictionary<string, string>
            {
                [goodSubscription.Url.ToString()] = CreateNode("new-good", "New good").RawLink,
                [badSubscription.Url.ToString()] = "not-a-node"
            }));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.Contains(persisted.Nodes, node => node.SubscriptionId == goodSubscription.Id && node.Name == "New good");
        Assert.Contains(persisted.Nodes, node => node.Id == cachedBadNode.Id);
        Assert.DoesNotContain(persisted.Nodes, node => node.Id == oldGoodNode.Id);
    }

    [Fact]
    public async Task InitializeAsync_DoesNotRewriteStateWhenStartupUpdateFailsAndFallbackDisabled()
    {
        var store = CreateStore();
        await store.SaveAsync(
            AppState.Empty with
            {
                Settings = AppSettings.Defaults with
                {
                    UpdateSubscriptionsOnStart = true,
                    ContinueWithCachedNodesWhenStartupUpdateFails = false
                },
                Subscriptions =
                [
                    new Subscription("sub-1", "默认订阅", new Uri("https://example.com/sub"), null, "old", 1)
                ],
                Nodes = [CreateNode()]
            },
            CancellationToken.None);
        using var httpClient = new HttpClient(new ThrowingHandler(new HttpRequestException("token=secret")));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);

        await viewModel.InitializeAsync(CancellationToken.None);

        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.Equal("old", persisted.Subscriptions[0].StatusMessage);
        Assert.Single(viewModel.Nodes);
    }

    [Fact]
    public async Task RefreshCommand_InvalidUrl_SetsSafeStatus()
    {
        var secretUrl = "not-a-url-token-secret";
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);
        viewModel.SubscriptionUrl = secretUrl;

        await ((RelayCommand)viewModel.RefreshCommand).ExecuteAsync();

        Assert.Contains("无效", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain(secretUrl, viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefreshCommand_UnexpectedFetchFailure_SetsSafeStatus()
    {
        using var httpClient = new HttpClient(new ThrowingHandler(
            new InvalidOperationException("token=secret at private.example")));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);
        viewModel.SubscriptionUrl = "https://private.example/token=secret";

        await ((RelayCommand)viewModel.RefreshCommand).ExecuteAsync();

        Assert.Contains("订阅更新失败", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain("private.example", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefreshCommand_EmptyResponseKeepsCachedNodes()
    {
        var store = CreateStore();
        using var httpClient = new HttpClient(new ResponseHandler("not-a-node"));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });
        viewModel.SubscriptionUrl = "https://example.com/sub";

        await ((RelayCommand)viewModel.RefreshCommand).ExecuteAsync();

        Assert.Single(viewModel.Nodes);
        Assert.Contains("订阅更新失败", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApplySettingsCommand_PersistsAndReloadsActiveCore()
    {
        var store = CreateStore();
        var node = CreateNode();
        var runner = new RecordingCoreRunner();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, runner, new RecordingRegistry(), trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [node], ActiveNodeId = node.Id });
        viewModel.Settings.RouteMode = RouteMode.Blacklist;
        viewModel.Settings.BlacklistRulesText = "example.com";
        viewModel.Settings.HealthIntervalSeconds = 75;
        var intervalChanged = 0;
        viewModel.HealthIntervalChanged += (_, _) => intervalChanged++;

        await ((RelayCommand)viewModel.ApplySettingsCommand).ExecuteAsync();

        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(RouteMode.Blacklist, persisted.Settings.Routing.Mode);
        Assert.Equal(["example.com"], persisted.Settings.Routing.UserBlacklistRules);
        Assert.Equal(TimeSpan.FromSeconds(75), persisted.Settings.HealthCheck.Interval);
        Assert.Equal(node.Id, runner.StartedNodeId);
        Assert.Equal(1, intervalChanged);
    }

    [Fact]
    public async Task ConnectCommand_AppliesAndPersistsEditedSettings()
    {
        var store = CreateStore();
        var coreRunner = new RecordingCoreRunner();
        var registry = new RecordingRegistry();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, coreRunner, registry, trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });
        viewModel.Settings.StartWithWindows = true;
        viewModel.Settings.UpdateSubscriptionsOnStart = true;
        viewModel.Settings.SystemProxyMode = SystemProxyMode.DoNotChange;
        viewModel.Settings.RouteMode = RouteMode.Global;
        viewModel.Settings.HealthCheckEnabled = false;
        viewModel.Settings.HealthIntervalSeconds = 75;
        viewModel.Settings.LocationRestrictionEnabled = true;
        viewModel.Settings.AllowedLocationsText = "US, California";

        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();

        Assert.NotNull(coreRunner.Settings);
        Assert.True(coreRunner.Settings.StartWithWindows);
        Assert.True(coreRunner.Settings.UpdateSubscriptionsOnStart);
        Assert.Equal(SystemProxyMode.DoNotChange, coreRunner.Settings.SystemProxyMode);
        Assert.Equal(RouteMode.Global, coreRunner.Settings.Routing.Mode);
        Assert.False(coreRunner.Settings.HealthCheck.Enabled);
        Assert.Equal(TimeSpan.FromSeconds(75), coreRunner.Settings.HealthCheck.Interval);
        Assert.True(coreRunner.Settings.LocationRestrictionEnabled);
        Assert.Equal([new GeoLocation("US", "California", null)], coreRunner.Settings.AllowedLocations);

        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(coreRunner.Settings.StartWithWindows, persisted.Settings.StartWithWindows);
        Assert.Equal(coreRunner.Settings.UpdateSubscriptionsOnStart, persisted.Settings.UpdateSubscriptionsOnStart);
        Assert.Equal(coreRunner.Settings.SystemProxyMode, persisted.Settings.SystemProxyMode);
        Assert.Equal(coreRunner.Settings.Routing.Mode, persisted.Settings.Routing.Mode);
        Assert.Equal(coreRunner.Settings.HealthCheck.Enabled, persisted.Settings.HealthCheck.Enabled);
        Assert.Equal(coreRunner.Settings.HealthCheck.Interval, persisted.Settings.HealthCheck.Interval);
        Assert.Equal(coreRunner.Settings.LocationRestrictionEnabled, persisted.Settings.LocationRestrictionEnabled);
        Assert.Equal(coreRunner.Settings.AllowedLocations, persisted.Settings.AllowedLocations);
        Assert.Contains(registry.Writes, write => write.Name == "A2Ray");
    }

    [Fact]
    public async Task ConnectCommand_PersistsSettingsAndStartupWhenNoNodeIsEligible()
    {
        var store = CreateStore();
        var coreRunner = new RecordingCoreRunner();
        var registry = new RecordingRegistry();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, coreRunner, registry, trayNotifier);
        viewModel.Settings.StartWithWindows = true;
        viewModel.Settings.RouteMode = RouteMode.Global;

        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();

        Assert.Equal(0, coreRunner.StartCount);
        Assert.Contains("没有符合条件", viewModel.StatusText, StringComparison.Ordinal);
        Assert.Contains(registry.Writes, write => write.Name == "A2Ray");
        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.True(persisted.Settings.StartWithWindows);
        Assert.Equal(RouteMode.Global, persisted.Settings.Routing.Mode);
    }

    [Fact]
    public async Task RefreshAndConnectCommands_DoNotRunAtTheSameTime()
    {
        using var handler = new BlockingHandler(CreateNode().RawLink);
        using var httpClient = new HttpClient(handler);
        using var trayNotifier = new TrayNotifier();
        var coreRunner = new RecordingCoreRunner();
        var viewModel = CreateViewModel(CreateStore(), httpClient, coreRunner, new RecordingRegistry(), trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });
        viewModel.SubscriptionUrl = "https://example.com/sub";

        var refreshTask = ((RelayCommand)viewModel.RefreshCommand).ExecuteAsync();
        await handler.WaitForRequestAsync();
        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();
        handler.Release();
        await refreshTask;

        Assert.Equal(0, coreRunner.StartCount);
        Assert.Single(viewModel.Nodes);
    }

    [Fact]
    public async Task ShutdownAsync_ClearsAppAppliedAutoProxyAndStopsCore()
    {
        var registry = new RecordingRegistry();
        var coreRunner = new RecordingCoreRunner();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, coreRunner, registry, trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });

        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();
        await viewModel.ShutdownAsync(CancellationToken.None);

        Assert.Equal(1, coreRunner.StopCount);
        Assert.Contains(registry.Writes, write =>
            write.SubKey == InternetSettingsKey && write.Name == "ProxyEnable" && Equals(write.Value, 0));
        Assert.Contains(registry.Deletes, delete =>
            delete.SubKey == InternetSettingsKey && delete.Name == "ProxyServer");
    }

    [Fact]
    public async Task ShutdownAsync_WaitsForInFlightConnectBeforeStoppingCore()
    {
        var registry = new RecordingRegistry();
        var coreRunner = new BlockingCoreRunner();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, coreRunner, registry, trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });

        var connectTask = ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();
        await coreRunner.WaitForStartAsync();
        var shutdownTask = viewModel.ShutdownAsync(CancellationToken.None);
        await Task.Delay(50);

        Assert.False(shutdownTask.IsCompleted);
        Assert.Equal(0, coreRunner.StopCount);

        coreRunner.ReleaseStart();
        await Task.WhenAll(connectTask, shutdownTask);

        Assert.Equal(1, coreRunner.StartCount);
        Assert.Equal(1, coreRunner.StopCount);
    }

    [Fact]
    public async Task ShutdownAsync_DoesNotClearProxyWhenAppDidNotApplyAutoProxy()
    {
        var registry = new RecordingRegistry();
        var coreRunner = new RecordingCoreRunner();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, coreRunner, registry, trayNotifier);

        await viewModel.ShutdownAsync(CancellationToken.None);

        Assert.Equal(1, coreRunner.StopCount);
        Assert.DoesNotContain(registry.Writes, write => write.SubKey == InternetSettingsKey);
        Assert.DoesNotContain(registry.Deletes, delete => delete.SubKey == InternetSettingsKey);
    }

    [Theory]
    [InlineData(SystemProxyMode.Clear)]
    [InlineData(SystemProxyMode.DoNotChange)]
    public async Task ApplySettingsCommand_ClearsAppOwnedProxyWhenActiveNodeBecomesIneligible(SystemProxyMode mode)
    {
        var registry = new RecordingRegistry();
        var coreRunner = new RecordingCoreRunner();
        var node = CreateNode();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, coreRunner, registry, trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [node], ActiveNodeId = node.Id });
        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();
        viewModel.LoadState(AppState.Empty with
        {
            Nodes = [node with { Status = NodeStatus.Unavailable }],
            ActiveNodeId = node.Id
        });
        viewModel.Settings.SystemProxyMode = mode;

        await ((RelayCommand)viewModel.ApplySettingsCommand).ExecuteAsync();

        Assert.Equal(1, coreRunner.StartCount);
        Assert.Contains(registry.Writes, write =>
            write.SubKey == InternetSettingsKey && write.Name == "ProxyEnable" && Equals(write.Value, 0));
        Assert.Contains(registry.Deletes, delete =>
            delete.SubKey == InternetSettingsKey && delete.Name == "ProxyServer");
    }

    [Fact]
    public async Task RunHealthMonitorOnceAsync_SwitchesAndPersistsActiveNode()
    {
        var store = CreateStore();
        var node1 = CreateNode("node-1", "Bad");
        var node2 = CreateNode("node-2", "Good");
        var state = AppState.Empty with { Nodes = [node1, node2], ActiveNodeId = "node-1" };
        await store.SaveAsync(state, CancellationToken.None);
        var coreRunner = new RecordingCoreRunner();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(
            store,
            httpClient,
            coreRunner,
            new RecordingRegistry(),
            trayNotifier,
            new FakeProbe(false));
        await viewModel.InitializeAsync(CancellationToken.None);

        await viewModel.RunHealthMonitorOnceAsync(CancellationToken.None);

        Assert.Equal("node-2", coreRunner.StartedNodeId);
        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.Equal("node-2", persisted.ActiveNodeId);
    }

    [Fact]
    public async Task RunHealthMonitorOnceAsync_RefreshesSubscriptionsWhenAllNodesFail()
    {
        var store = CreateStore();
        await store.SaveAsync(
            AppState.Empty with
            {
                Settings = AppSettings.Defaults with
                {
                    HealthCheck = AppSettings.Defaults.HealthCheck with { AutoUpdateSubscriptionsEnabled = true }
                },
                Subscriptions =
                [
                    new Subscription("sub-1", "默认订阅", new Uri("https://example.com/sub"), null, "", 0)
                ],
                Nodes = [CreateNode("node-1", "Bad", NodeStatus.Unavailable)],
                ActiveNodeId = "node-1"
            },
            CancellationToken.None);
        using var httpClient = new HttpClient(new ResponseHandler(CreateNode("node-2", "Updated").RawLink));
        using var trayNotifier = new TrayNotifier();
        var coreRunner = new RecordingCoreRunner();
        var viewModel = CreateViewModel(
            store,
            httpClient,
            coreRunner,
            new RecordingRegistry(),
            trayNotifier,
            new FakeProbe(false));
        await viewModel.InitializeAsync(CancellationToken.None);

        await viewModel.RunHealthMonitorOnceAsync(CancellationToken.None);

        var persisted = await store.LoadAsync(CancellationToken.None);
        Assert.Single(persisted.Nodes);
        Assert.Equal(persisted.Nodes[0].Id, coreRunner.StartedNodeId);
        Assert.Contains("订阅更新成功", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunHealthMonitorOnceAsync_NoOpsWhenDisabled()
    {
        var store = CreateStore();
        await store.SaveAsync(
            AppState.Empty with
            {
                Settings = AppSettings.Defaults with
                {
                    HealthCheck = AppSettings.Defaults.HealthCheck with { Enabled = false }
                },
                Nodes = [CreateNode()],
                ActiveNodeId = "node-1"
            },
            CancellationToken.None);
        var coreRunner = new RecordingCoreRunner();
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var probe = new FakeProbe(false);
        var viewModel = CreateViewModel(store, httpClient, coreRunner, new RecordingRegistry(), trayNotifier, probe);
        await viewModel.InitializeAsync(CancellationToken.None);
        var startsBeforeMonitor = coreRunner.StartCount;

        await viewModel.RunHealthMonitorOnceAsync(CancellationToken.None);

        Assert.Equal(0, probe.CallCount);
        Assert.Equal(startsBeforeMonitor, coreRunner.StartCount);
    }

    [Fact]
    public async Task ConnectCommand_MissingCore_SetsSafeStatus()
    {
        var coreRunner = new RecordingCoreRunner(new FileNotFoundException("C:\\secret\\xray.exe"));
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(CreateStore(), httpClient, coreRunner, new RecordingRegistry(), trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });

        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();

        Assert.Contains("连接失败", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain(CreateNode().RawLink, viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectCommand_RegistryFailure_SetsSafeStatus()
    {
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(
            CreateStore(),
            httpClient,
            new RecordingCoreRunner(),
            new ThrowingRegistry(),
            trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });

        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();

        Assert.Contains("连接失败", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", viewModel.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectCommand_StateSaveFailure_SetsSafeStatus()
    {
        var directoryPath = CreateTemporaryDirectory();
        var store = new JsonStateStore(directoryPath);
        using var httpClient = new HttpClient(new ResponseHandler(""));
        using var trayNotifier = new TrayNotifier();
        var viewModel = CreateViewModel(store, httpClient, new RecordingCoreRunner(), new RecordingRegistry(), trayNotifier);
        viewModel.LoadState(AppState.Empty with { Nodes = [CreateNode()] });

        await ((RelayCommand)viewModel.ConnectCommand).ExecuteAsync();

        Assert.Contains("连接失败", viewModel.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain(directoryPath, viewModel.StatusText, StringComparison.Ordinal);
    }

    private static MainViewModel CreateViewModel(
        JsonStateStore store,
        HttpClient httpClient,
        IProxyCoreRunner coreRunner,
        IRegistryGateway registry,
        TrayNotifier trayNotifier,
        IHealthProbe? healthProbe = null)
    {
        return new MainViewModel(
            store,
            new SubscriptionService(httpClient),
            coreRunner,
            new RuntimeMonitor(
                new HealthCheckService(healthProbe ?? new FakeProbe(true)),
                new FailoverCoordinator(),
                coreRunner),
            new SystemProxyManager(registry),
            new StartupManager(registry, () => "A2Ray.exe"),
            trayNotifier);
    }

    private static JsonStateStore CreateStore()
    {
        return new JsonStateStore(Path.Combine(CreateTemporaryDirectory(), "state.json"));
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "A2Ray.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static ProxyNode CreateNode(
        string id = "node-1",
        string name = "Test node",
        NodeStatus status = NodeStatus.Available)
    {
        return new ProxyNode(
            id,
            name,
            ProxyProtocol.Vless,
            "example.com",
            443,
            "sub-1",
            $"vless://user-secret-{id}@example.com:443#{name}",
            status,
            new GeoLocation("US", "California", null));
    }

    private sealed class RecordingCoreRunner : IProxyCoreRunner
    {
        private readonly Exception? _startException;

        public RecordingCoreRunner(Exception? startException = null)
        {
            _startException = startException;
        }

        public AppSettings? Settings { get; private set; }
        public string? StartedNodeId { get; private set; }
        public int StartCount { get; private set; }
        public int StopCount { get; private set; }

        public Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
        {
            if (_startException is not null)
            {
                return Task.FromException(_startException);
            }

            StartCount++;
            StartedNodeId = node.Id;
            Settings = settings;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopCount++;
            return Task.CompletedTask;
        }
    }

    private class RecordingRegistry : IRegistryGateway
    {
        private readonly Dictionary<(string SubKey, string Name), object> _values = new()
        {
            [(InternetSettingsKey, "ProxyEnable")] = 0
        };

        public List<(string SubKey, string Name, object Value)> Writes { get; } = [];
        public List<(string SubKey, string Name)> Deletes { get; } = [];

        public RegistryValue GetCurrentUserValue(string subKey, string name)
        {
            return _values.TryGetValue((subKey, name), out var value)
                ? new RegistryValue(true, value)
                : new RegistryValue(false, null);
        }

        public virtual void SetCurrentUserValue(string subKey, string name, object value)
        {
            Writes.Add((subKey, name, value));
            _values[(subKey, name)] = value;
        }

        public virtual void DeleteCurrentUserValue(string subKey, string name)
        {
            Deletes.Add((subKey, name));
            _values.Remove((subKey, name));
        }
    }

    private sealed class FakeProbe : IHealthProbe
    {
        private readonly bool _available;

        public FakeProbe(bool available)
        {
            _available = available;
        }

        public int CallCount { get; private set; }

        public Task<HealthCheckResult> CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new HealthCheckResult(_available, target, _available ? "OK" : "Failed"));
        }
    }

    private sealed class ThrowingRegistry : RecordingRegistry
    {
        public override void SetCurrentUserValue(string subKey, string name, object value)
        {
            throw new InvalidOperationException("secret registry details");
        }

        public override void DeleteCurrentUserValue(string subKey, string name)
        {
            throw new InvalidOperationException("secret registry details");
        }
    }

    private sealed class ResponseHandler : HttpMessageHandler
    {
        private readonly string _content;

        public ResponseHandler(string content)
        {
            _content = content;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_content)
            });
        }
    }

    private sealed class MappedResponseHandler : HttpMessageHandler
    {
        private readonly IReadOnlyDictionary<string, string> _contentByUrl;

        public MappedResponseHandler(IReadOnlyDictionary<string, string> contentByUrl)
        {
            _contentByUrl = contentByUrl;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var content = request.RequestUri is not null
                && _contentByUrl.TryGetValue(request.RequestUri.ToString(), out var mappedContent)
                    ? mappedContent
                    : "";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content)
            });
        }
    }

    private sealed class BlockingHandler : HttpMessageHandler
    {
        private readonly string _content;
        private readonly TaskCompletionSource _requestStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BlockingHandler(string content)
        {
            _content = content;
        }

        public Task WaitForRequestAsync() => _requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public void Release() => _release.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            _requestStarted.TrySetResult();
            await _release.Task.WaitAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_content)
            };
        }
    }

    private sealed class BlockingCoreRunner : IProxyCoreRunner
    {
        private readonly TaskCompletionSource _startEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _releaseStart = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int StartCount { get; private set; }
        public int StopCount { get; private set; }

        public async Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
        {
            StartCount++;
            _startEntered.TrySetResult();
            await _releaseStart.Task.WaitAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopCount++;
            return Task.CompletedTask;
        }

        public Task WaitForStartAsync() => _startEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public void ReleaseStart() => _releaseStart.TrySetResult();
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        private readonly Exception _exception;

        public ThrowingHandler(Exception exception)
        {
            _exception = exception;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromException<HttpResponseMessage>(_exception);
        }
    }
}
