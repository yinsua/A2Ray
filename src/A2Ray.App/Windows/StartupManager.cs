namespace A2Ray.App.Windows;

public sealed class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly IRegistryGateway _registry;

    public StartupManager(IRegistryGateway registry)
    {
        _registry = registry;
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            _registry.SetCurrentUserValue(RunKey, "A2Ray", Environment.ProcessPath ?? "A2Ray.exe");
            return;
        }

        _registry.DeleteCurrentUserValue(RunKey, "A2Ray");
    }
}
