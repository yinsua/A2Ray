namespace A2Ray.App.Windows;

public sealed class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly IRegistryGateway _registry;
    private readonly Func<string?> _processPathProvider;

    public StartupManager(IRegistryGateway registry)
        : this(registry, () => Environment.ProcessPath)
    {
    }

    public StartupManager(IRegistryGateway registry, Func<string?> processPathProvider)
    {
        _registry = registry;
        _processPathProvider = processPathProvider;
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            var processPath = _processPathProvider() ?? "A2Ray.exe";
            _registry.SetCurrentUserValue(RunKey, "A2Ray", $"\"{processPath}\"");
            return;
        }

        _registry.DeleteCurrentUserValue(RunKey, "A2Ray");
    }
}
