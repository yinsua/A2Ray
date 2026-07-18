using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using A2Ray.App.Windows;
using A2Ray.Core.Diagnostics;
using A2Ray.Core.Geo;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Routing;
using A2Ray.Core.Selection;
using A2Ray.Core.Subscriptions;
using Application = System.Windows.Application;

namespace A2Ray.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private AppState _state = AppState.Empty;
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly JsonStateStore _stateStore;
    private readonly SubscriptionService _subscriptionService;
    private readonly IProxyCoreRunner _proxyCoreRunner;
    private readonly RuntimeMonitor _runtimeMonitor;
    private readonly SystemProxyManager _systemProxyManager;
    private readonly StartupManager _startupManager;
    private readonly TrayNotifier _trayNotifier;
    private readonly Dispatcher? _dispatcher;
    private string _statusText = "未连接";
    private string _subscriptionUrl = "";
    private bool _appAppliedAutoProxy;
    private readonly CancellationToken _lifetimeToken;

    public MainViewModel(
        JsonStateStore stateStore,
        SubscriptionService subscriptionService,
        IProxyCoreRunner proxyCoreRunner,
        RuntimeMonitor runtimeMonitor,
        SystemProxyManager systemProxyManager,
        StartupManager startupManager,
        TrayNotifier trayNotifier,
        CancellationToken lifetimeToken = default)
    {
        _stateStore = stateStore;
        _subscriptionService = subscriptionService;
        _proxyCoreRunner = proxyCoreRunner;
        _runtimeMonitor = runtimeMonitor;
        _systemProxyManager = systemProxyManager;
        _startupManager = startupManager;
        _trayNotifier = trayNotifier;
        _lifetimeToken = lifetimeToken;
        _dispatcher = Application.Current?.Dispatcher;
        RefreshCommand = new RelayCommand(
            RefreshSubscriptionsAsync,
            onError: _ => ReportCommandFailure("订阅更新失败，请稍后重试"));
        ConnectCommand = new RelayCommand(
            ConnectFirstAvailableNodeAsync,
            onError: _ => ReportCommandFailure("连接失败，请检查核心程序和系统设置"));
        ApplySettingsCommand = new RelayCommand(
            ApplySettingsAsync,
            onError: _ => ReportCommandFailure("应用设置失败，已保留当前连接"));
        LoadState(_state);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? HealthIntervalChanged;
    public ObservableCollection<NodeRowViewModel> Nodes { get; } = [];
    public SettingsViewModel Settings { get; } = new();
    public Array SystemProxyModes { get; } = Enum.GetValues<SystemProxyMode>();
    public Array RouteModes { get; } = Enum.GetValues<RouteMode>();
    public string SubscriptionUrl
    {
        get => _subscriptionUrl;
        set
        {
            if (_subscriptionUrl == value)
            {
                return;
            }

            _subscriptionUrl = value;
            RunOnUiThread(() => OnPropertyChanged());
        }
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            _statusText = LogSanitizer.Redact(value);
            RunOnUiThread(() => OnPropertyChanged());
        }
    }

    public ICommand RefreshCommand { get; }
    public ICommand ConnectCommand { get; }
    public ICommand ApplySettingsCommand { get; }
    public TimeSpan CurrentHealthInterval => _state.Settings.HealthCheck.Interval;

    public void LoadState(AppState state)
    {
        _state = state;
        RunOnUiThread(() =>
        {
            Settings.LoadFrom(state.Settings);
            Nodes.Clear();
            foreach (var node in state.Nodes.Select(node => NodeRowViewModel.FromNode(node, state.ActiveNodeId)))
            {
                Nodes.Add(node);
            }
        });
        SubscriptionUrl = state.Subscriptions.FirstOrDefault()?.Url.ToString() ?? "";
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var state = await _stateStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        LoadState(state);
        _startupManager.SetEnabled(_state.Settings.StartWithWindows);
        if (_state.Settings.UpdateSubscriptionsOnStart && _state.Subscriptions.Count > 0)
        {
            await RunExclusiveAsync(() => RefreshExistingSubscriptionsAsync(
                    cancellationToken,
                    _state.Settings.ContinueWithCachedNodesWhenStartupUpdateFails))
                .ConfigureAwait(false);
        }


        var activeNode = FindEligibleActiveNode();
        if (activeNode is not null)
        {
            await _proxyCoreRunner.StartAsync(activeNode, _state.Settings, cancellationToken).ConfigureAwait(false);
            ApplySystemProxy(_state.Settings.SystemProxyMode);
            StatusText = $"已连接：{activeNode.Name}";
        }
    }

    public async Task RunHealthMonitorOnceAsync(CancellationToken cancellationToken)
    {
        await RunExclusiveAsync(() => RunHealthMonitorOnceCoreAsync(cancellationToken)).ConfigureAwait(false);
    }

    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            try
            {
                if (_appAppliedAutoProxy)
                {
                    _systemProxyManager.RestoreOwnedSettings();
                    _appAppliedAutoProxy = false;
                }
            }
            catch
            {
                // Exit cleanup is best-effort.
            }

            try
            {
                await _proxyCoreRunner.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Exit cleanup is best-effort.
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task RefreshSubscriptionsAsync()
    {
        await RunExclusiveAsync(() => RefreshSubscriptionsCoreAsync(_lifetimeToken)).ConfigureAwait(false);
    }

    private async Task RefreshSubscriptionsCoreAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(SubscriptionUrl))
        {
            StatusText = "请输入订阅链接";
            return;
        }

        if (!Uri.TryCreate(SubscriptionUrl, UriKind.Absolute, out var subscriptionUri)
            || (subscriptionUri.Scheme != Uri.UriSchemeHttp && subscriptionUri.Scheme != Uri.UriSchemeHttps))
        {
            StatusText = "订阅链接无效";
            return;
        }

        SyncSettingsToState();

        var subscription = new Subscription(
            Id: Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(SubscriptionUrl))).ToLowerInvariant(),
            Name: "默认订阅",
            Url: subscriptionUri,
            LastUpdatedAt: null,
            StatusMessage: "",
            NodeCount: 0);
        var result = await _subscriptionService.UpdateAsync(subscription, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            ReportCommandFailure("订阅更新失败，请稍后重试");
            return;
        }

        _state = _state with { Subscriptions = [result.Subscription], Nodes = result.Nodes };
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        LoadState(_state);
        StatusText = $"订阅更新成功：{result.Nodes.Count} 个节点";
    }

    private async Task RunHealthMonitorOnceCoreAsync(CancellationToken cancellationToken)
    {
        if (!_state.Settings.HealthCheck.Enabled || string.IsNullOrWhiteSpace(_state.ActiveNodeId))
        {
            return;
        }

        var result = await _runtimeMonitor.RunOnceAsync(_state, cancellationToken).ConfigureAwait(false);
        if (!result.HealthAvailable)
        {
            _state = _state with { ActiveNodeId = result.ActiveNodeId, Nodes = result.Nodes };
            await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
            LoadState(_state);
        }

        if (result.SwitchedNode)
        {
            StatusText = result.Message;
            NotifySafely(result.Message);
        }

        if (result.ShouldUpdateSubscriptions)
        {
            StatusText = "所有本地节点不可用，正在更新订阅";
            var refreshedNodeCount = await RefreshExistingSubscriptionsAsync(
                    cancellationToken,
                    preserveCachedNodesOnFailure: true)
                .ConfigureAwait(false);
            if (refreshedNodeCount > 0)
            {
                var retry = await _runtimeMonitor.RecoverAsync(_state, cancellationToken).ConfigureAwait(false);
                _state = _state with { ActiveNodeId = retry.ActiveNodeId, Nodes = retry.Nodes };
                await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
                LoadState(_state);
                if (retry.SwitchedNode)
                {
                    StatusText = $"订阅更新成功：{refreshedNodeCount} 个节点，{retry.Message}";
                    NotifySafely(StatusText);
                }
                else
                {
                    StatusText = "自动恢复失败，需要用户处理";
                    NotifySafely(StatusText);
                }
            }
        }
    }

    private async Task<int> RefreshExistingSubscriptionsAsync(
        CancellationToken cancellationToken,
        bool preserveCachedNodesOnFailure)
    {
        if (_state.Subscriptions.Count == 0)
        {
            return 0;
        }

        var cachedNodesBySubscription = _state.Nodes
            .GroupBy(node => node.SubscriptionId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var updatedSubscriptions = new List<Subscription>();
        var updatedNodes = new List<A2Ray.Core.Nodes.ProxyNode>();
        var refreshedNodeCount = 0;

        foreach (var subscription in _state.Subscriptions)
        {
            var result = await _subscriptionService.UpdateAsync(subscription, cancellationToken).ConfigureAwait(false);
            updatedSubscriptions.Add(result.Subscription);
            if (result.Success)
            {
                updatedNodes.AddRange(result.Nodes);
                refreshedNodeCount += result.Nodes.Count;
            }
            else if (preserveCachedNodesOnFailure
                && cachedNodesBySubscription.TryGetValue(subscription.Id, out var cachedNodes))
            {
                updatedNodes.AddRange(cachedNodes);
            }
        }

        if (updatedNodes.Count == 0 && !preserveCachedNodesOnFailure)
        {
            return 0;
        }

        _state = _state with
        {
            Subscriptions = updatedSubscriptions,
            Nodes = updatedNodes.Count > 0 ? updatedNodes : _state.Nodes
        };
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        LoadState(_state);

        if (refreshedNodeCount > 0)
        {
            StatusText = $"订阅更新成功：{refreshedNodeCount} 个节点";
        }
        else
        {
            StatusText = "订阅更新失败，继续使用缓存节点";
        }

        return refreshedNodeCount;
    }

    private async Task ConnectFirstAvailableNodeAsync()
    {
        await RunExclusiveAsync(() => ConnectFirstAvailableNodeCoreAsync(_lifetimeToken)).ConfigureAwait(false);
    }

    private async Task ConnectFirstAvailableNodeCoreAsync(CancellationToken cancellationToken)
    {
        SyncSettingsToState();
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        _startupManager.SetEnabled(_state.Settings.StartWithWindows);

        var candidate = FindEligibleActiveNode()
            ?? NodeSelector.NextCandidate(_state.Nodes, _state.ActiveNodeId, _state.Settings);
        if (candidate is null)
        {
            StatusText = "没有符合条件的节点";
            NotifySafely(StatusText);
            return;
        }

        await _proxyCoreRunner.StartAsync(candidate, _state.Settings, cancellationToken).ConfigureAwait(false);
        ApplySystemProxy(_state.Settings.SystemProxyMode);

        _state = _state with { ActiveNodeId = candidate.Id };
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        LoadState(_state);
        StatusText = $"已连接：{candidate.Name}";
        NotifySafely(StatusText);
    }

    private async Task ApplySettingsAsync()
    {
        await RunExclusiveAsync(() => ApplySettingsCoreAsync(_lifetimeToken)).ConfigureAwait(false);
    }

    private async Task ApplySettingsCoreAsync(CancellationToken cancellationToken)
    {
        var previousInterval = _state.Settings.HealthCheck.Interval;
        SyncSettingsToState();
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        _startupManager.SetEnabled(_state.Settings.StartWithWindows);

        var activeNode = FindEligibleActiveNode();
        if (activeNode is not null)
        {
            await _proxyCoreRunner.StartAsync(activeNode, _state.Settings, cancellationToken).ConfigureAwait(false);
        }

        ApplySystemProxyForSettings(activeNode is not null);

        LoadState(_state);
        if (previousInterval != _state.Settings.HealthCheck.Interval)
        {
            HealthIntervalChanged?.Invoke(this, EventArgs.Empty);
        }

        StatusText = "设置已应用";
    }

    private A2Ray.Core.Nodes.ProxyNode? FindEligibleActiveNode()
    {
        var activeNode = _state.Nodes.FirstOrDefault(node => node.Id == _state.ActiveNodeId);
        return activeNode is not null
            && activeNode.Status != A2Ray.Core.Nodes.NodeStatus.Unavailable
            && LocationPolicy.IsAllowed(
                activeNode.GeoLocation,
                _state.Settings.LocationRestrictionEnabled,
                _state.Settings.AllowedLocations)
                ? activeNode
                : null;
    }

    private void ApplySystemProxy(SystemProxyMode mode)
    {
        _systemProxyManager.Apply(mode, httpPort: 10809);
        _appAppliedAutoProxy = mode == SystemProxyMode.AutoConfigure;
    }

    private void ApplySystemProxyForSettings(bool hasActiveNode)
    {
        if (_state.Settings.SystemProxyMode == SystemProxyMode.AutoConfigure && !hasActiveNode)
        {
            return;
        }

        ApplySystemProxy(_state.Settings.SystemProxyMode);
    }

    private async Task RunExclusiveAsync(Func<Task> operation)
    {
        if (!await _operationGate.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await operation().ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private void SyncSettingsToState()
    {
        _state = _state with { Settings = Settings.ApplyTo(_state.Settings) };
    }

    private void ReportCommandFailure(string message)
    {
        StatusText = message;
        NotifySafely(message);
    }

    private void NotifySafely(string message)
    {
        try
        {
            _trayNotifier.Notify("A2Ray", LogSanitizer.Redact(message));
        }
        catch
        {
            // Notifications are best-effort and must not crash command execution.
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void RunOnUiThread(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            action();
            return;
        }

        _dispatcher.BeginInvoke(action);
    }
}
