using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using A2Ray.App.Windows;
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

    public MainViewModel(
        JsonStateStore stateStore,
        SubscriptionService subscriptionService,
        IProxyCoreRunner proxyCoreRunner,
        RuntimeMonitor runtimeMonitor,
        SystemProxyManager systemProxyManager,
        StartupManager startupManager,
        TrayNotifier trayNotifier)
    {
        _stateStore = stateStore;
        _subscriptionService = subscriptionService;
        _proxyCoreRunner = proxyCoreRunner;
        _runtimeMonitor = runtimeMonitor;
        _systemProxyManager = systemProxyManager;
        _startupManager = startupManager;
        _trayNotifier = trayNotifier;
        _dispatcher = Application.Current?.Dispatcher;
        RefreshCommand = new RelayCommand(
            RefreshSubscriptionsAsync,
            onError: _ => ReportCommandFailure("订阅更新失败，请稍后重试"));
        ConnectCommand = new RelayCommand(
            ConnectFirstAvailableNodeAsync,
            onError: _ => ReportCommandFailure("连接失败，请检查核心程序和系统设置"));
        LoadState(_state);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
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
            _statusText = value;
            RunOnUiThread(() => OnPropertyChanged());
        }
    }

    public ICommand RefreshCommand { get; }
    public ICommand ConnectCommand { get; }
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
        if (_state.Settings.UpdateSubscriptionsOnStart && _state.Subscriptions.Count > 0)
        {
            await RunExclusiveAsync(() => RefreshExistingSubscriptionsAsync(
                    cancellationToken,
                    _state.Settings.ContinueWithCachedNodesWhenStartupUpdateFails))
                .ConfigureAwait(false);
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
                    _systemProxyManager.Apply(SystemProxyMode.Clear, httpPort: 10809);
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
        await RunExclusiveAsync(() => RefreshSubscriptionsCoreAsync(CancellationToken.None)).ConfigureAwait(false);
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
        if (result.SwitchedNode)
        {
            _state = _state with { ActiveNodeId = result.ActiveNodeId };
            await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
            LoadState(_state);
            StatusText = result.Message;
            NotifySafely(result.Message);
        }

        if (result.ShouldUpdateSubscriptions)
        {
            StatusText = "所有本地节点不可用，正在更新订阅";
            await RefreshExistingSubscriptionsAsync(cancellationToken, preserveCachedNodesOnFailure: true)
                .ConfigureAwait(false);
        }
    }

    private async Task RefreshExistingSubscriptionsAsync(
        CancellationToken cancellationToken,
        bool preserveCachedNodesOnFailure)
    {
        if (_state.Subscriptions.Count == 0)
        {
            return;
        }

        var updatedSubscriptions = new List<Subscription>();
        var updatedNodes = new List<A2Ray.Core.Nodes.ProxyNode>();

        foreach (var subscription in _state.Subscriptions)
        {
            var result = await _subscriptionService.UpdateAsync(subscription, cancellationToken).ConfigureAwait(false);
            updatedSubscriptions.Add(result.Subscription);
            if (result.Success)
            {
                updatedNodes.AddRange(result.Nodes);
            }
        }

        if (updatedNodes.Count == 0 && !preserveCachedNodesOnFailure)
        {
            return;
        }

        _state = _state with
        {
            Subscriptions = updatedSubscriptions,
            Nodes = updatedNodes.Count > 0 ? updatedNodes : _state.Nodes
        };
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        LoadState(_state);

        if (updatedNodes.Count > 0)
        {
            StatusText = $"订阅更新成功：{updatedNodes.Count} 个节点";
        }
        else
        {
            StatusText = "订阅更新失败，继续使用缓存节点";
        }
    }

    private async Task ConnectFirstAvailableNodeAsync()
    {
        await RunExclusiveAsync(() => ConnectFirstAvailableNodeCoreAsync(CancellationToken.None)).ConfigureAwait(false);
    }

    private async Task ConnectFirstAvailableNodeCoreAsync(CancellationToken cancellationToken)
    {
        SyncSettingsToState();
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        _startupManager.SetEnabled(_state.Settings.StartWithWindows);

        var candidate = NodeSelector.NextCandidate(_state.Nodes, _state.ActiveNodeId, _state.Settings);
        if (candidate is null)
        {
            StatusText = "没有符合条件的节点";
            NotifySafely(StatusText);
            return;
        }

        await _proxyCoreRunner.StartAsync(candidate, _state.Settings, cancellationToken).ConfigureAwait(false);
        _systemProxyManager.Apply(_state.Settings.SystemProxyMode, httpPort: 10809);
        if (_state.Settings.SystemProxyMode == SystemProxyMode.AutoConfigure)
        {
            _appAppliedAutoProxy = true;
        }
        else if (_state.Settings.SystemProxyMode == SystemProxyMode.Clear)
        {
            _appAppliedAutoProxy = false;
        }

        _state = _state with { ActiveNodeId = candidate.Id };
        await _stateStore.SaveAsync(_state, cancellationToken).ConfigureAwait(false);
        LoadState(_state);
        StatusText = $"已连接：{candidate.Name}";
        NotifySafely(StatusText);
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
            _trayNotifier.Notify("A2Ray", message);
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
