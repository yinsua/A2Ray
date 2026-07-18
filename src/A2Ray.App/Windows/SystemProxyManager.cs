using A2Ray.Core.Persistence;

namespace A2Ray.App.Windows;

public sealed class SystemProxyManager
{
    private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private readonly IRegistryGateway _registry;
    private ProxySnapshot? _snapshot;

    public SystemProxyManager(IRegistryGateway registry)
    {
        _registry = registry;
    }

    public void Apply(SystemProxyMode mode, int httpPort)
    {
        switch (mode)
        {
            case SystemProxyMode.Clear:
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyEnable", 0);
                _registry.DeleteCurrentUserValue(InternetSettingsKey, "ProxyServer");
                _snapshot = null;
                _registry.NotifyInternetSettingsChanged();
                break;
            case SystemProxyMode.AutoConfigure:
                _snapshot ??= new ProxySnapshot(
                    _registry.GetCurrentUserValue(InternetSettingsKey, "ProxyEnable"),
                    _registry.GetCurrentUserValue(InternetSettingsKey, "ProxyServer"));
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyEnable", 1);
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyServer", $"127.0.0.1:{httpPort}");
                _registry.NotifyInternetSettingsChanged();
                break;
            case SystemProxyMode.DoNotChange:
                RestoreOwnedSettings();
                break;
            default:
                throw new InvalidOperationException($"Unsupported system proxy mode: {mode}.");
        }
    }

    public void RestoreOwnedSettings()
    {
        var snapshot = _snapshot;
        if (snapshot is null)
        {
            return;
        }

        RestoreValue("ProxyEnable", snapshot.ProxyEnable);
        RestoreValue("ProxyServer", snapshot.ProxyServer);
        _snapshot = null;
        _registry.NotifyInternetSettingsChanged();
    }

    private void RestoreValue(string name, RegistryValue value)
    {
        if (value.Exists && value.Value is not null)
        {
            _registry.SetCurrentUserValue(InternetSettingsKey, name, value.Value);
        }
        else
        {
            _registry.DeleteCurrentUserValue(InternetSettingsKey, name);
        }
    }

    private sealed record ProxySnapshot(RegistryValue ProxyEnable, RegistryValue ProxyServer);
}
