using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;

namespace A2Ray.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private AppState _state = AppState.Empty;
    private string _statusText = "未连接";

    public MainViewModel()
    {
        RefreshCommand = new RelayCommand(() =>
        {
            StatusText = "订阅刷新将在服务接入后执行";
            return Task.CompletedTask;
        });
        ConnectCommand = new RelayCommand(() =>
        {
            StatusText = "连接将在代理核心接入后执行";
            return Task.CompletedTask;
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<NodeRowViewModel> Nodes { get; } = [];

    public SettingsViewModel Settings { get; } = new();

    public Array SystemProxyModes { get; } = Enum.GetValues<SystemProxyMode>();

    public Array RouteModes { get; } = Enum.GetValues<RouteMode>();

    public string SubscriptionUrl { get; set; } = "";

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
        Nodes.Clear();
        foreach (var node in state.Nodes.Select(node => NodeRowViewModel.FromNode(node, state.ActiveNodeId)))
        {
            Nodes.Add(node);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
