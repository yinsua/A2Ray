using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using A2Ray.App.Windows;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Routing;
using A2Ray.Core.Selection;
using A2Ray.Core.Subscriptions;

namespace A2Ray.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private AppState _state = AppState.Empty;
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly JsonStateStore _stateStore;
    private readonly SubscriptionService _subscriptionService;
    private readonly IProxyCoreRunner _proxyCoreRunner;
    private readonly SystemProxyManager _systemProxyManager;
    private readonly StartupManager _startupManager;
    private readonly TrayNotifier _trayNotifier;
    private string _statusText = "未连接";
    private string _subscriptionUrl = "";
    private bool _appAppliedAutoProxy;

    public MainViewModel(
        JsonStateStore stateStore,
        SubscriptionService subscriptionService,
        IProxyCoreRunner proxyCoreRunner,
        SystemProxyManager systemProxyManager,
        StartupManager startupManager,
        TrayNotifier trayNotifier)
    {
        _stateStore = stateStore;
        _subscriptionService = subscriptionService;
        _proxyCoreRunner = proxyCoreRunner;
        _systemProxyManager = systemProxyManager;
        _startupManager = startupManager;
        _trayNotifier = trayNotifier;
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
            OnPropertyChanged();
        }
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public ICommand RefreshCommand { get; }
    public ICommand ConnectCommand { get; }

    public void LoadState(AppState state)
    {
        _state = state;
        Settings.LoadFrom(state.Settings);
        SubscriptionUrl = state.Subscriptions.FirstOrDefault()?.Url.ToString() ?? "";
        Nodes.Clear();
        foreach (var node in state.Nodes.Select(node => NodeRowViewModel.FromNode(node, state.ActiveNodeId)))
        {
            Nodes.Add(node);
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var state = await _stateStore.LoadAsync(cancellationToken);
        LoadState(state);
        if (_state.Settings.UpdateSubscriptionsOnStart && !string.IsNullOrWhiteSpace(SubscriptionUrl))
        {
            await RunExclusiveAsync(() => RefreshSubscriptionsCoreAsync(cancellationToken));
        }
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
        await RunExclusiveAsync(() => RefreshSubscriptionsCoreAsync(CancellationToken.None));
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
        var result = await _subscriptionService.UpdateAsync(subscription, cancellationToken);
        if (!result.Success)
        {
            ReportCommandFailure("订阅更新失败，请稍后重试");
            return;
        }

        _state = _state with { Subscriptions = [result.Subscription], Nodes = result.Nodes };
        await _stateStore.SaveAsync(_state, cancellationToken);
        LoadState(_state);
        StatusText = $"订阅更新成功：{result.Nodes.Count} 个节点";
    }

    private async Task ConnectFirstAvailableNodeAsync()
    {
        await RunExclusiveAsync(() => ConnectFirstAvailableNodeCoreAsync(CancellationToken.None));
    }

    private async Task ConnectFirstAvailableNodeCoreAsync(CancellationToken cancellationToken)
    {
        SyncSettingsToState();
        await _stateStore.SaveAsync(_state, cancellationToken);
        _startupManager.SetEnabled(_state.Settings.StartWithWindows);

        var candidate = NodeSelector.NextCandidate(_state.Nodes, _state.ActiveNodeId, _state.Settings);
        if (candidate is null)
        {
            StatusText = "没有符合条件的节点";
            NotifySafely(StatusText);
            return;
        }

        await _proxyCoreRunner.StartAsync(candidate, _state.Settings, cancellationToken);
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
        await _stateStore.SaveAsync(_state, cancellationToken);
        LoadState(_state);
        StatusText = $"已连接：{candidate.Name}";
        NotifySafely(StatusText);
    }

    private async Task RunExclusiveAsync(Func<Task> operation)
    {
        if (!await _operationGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            await operation();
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
}
