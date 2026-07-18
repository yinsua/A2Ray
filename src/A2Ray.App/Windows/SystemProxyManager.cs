using A2Ray.Core.Persistence;

namespace A2Ray.App.Windows;

public sealed class SystemProxyManager
{
    private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private readonly IRegistryGateway _registry;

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
                break;
            case SystemProxyMode.AutoConfigure:
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyEnable", 1);
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyServer", $"127.0.0.1:{httpPort}");
                break;
            case SystemProxyMode.DoNotChange:
                break;
            default:
                throw new InvalidOperationException($"Unsupported system proxy mode: {mode}.");
        }
    }
}
