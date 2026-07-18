using A2Ray.App.Windows;
using A2Ray.Core.Persistence;
using Xunit;

namespace A2Ray.App.Tests.Windows;

public sealed class WindowsManagerTests
{
    private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [Fact]
    public void Apply_Clear_DisablesProxyAndDeletesProxyServer()
    {
        var registry = new RecordingRegistryGateway();
        var manager = new SystemProxyManager(registry);

        manager.Apply(SystemProxyMode.Clear, 10809);

        Assert.Equal([(InternetSettingsKey, "ProxyEnable", (object)0)], registry.Writes);
        Assert.Equal([(InternetSettingsKey, "ProxyServer")], registry.Deletes);
    }

    [Fact]
    public void Apply_AutoConfigure_SetsLoopbackProxyServer()
    {
        var registry = new RecordingRegistryGateway(
            (InternetSettingsKey, "ProxyEnable", 1),
            (InternetSettingsKey, "ProxyServer", "corp.example:8080"));
        var manager = new SystemProxyManager(registry);

        manager.Apply(SystemProxyMode.AutoConfigure, 10809);

        Assert.Equal(
        [
            (InternetSettingsKey, "ProxyEnable", (object)1),
            (InternetSettingsKey, "ProxyServer", (object)"127.0.0.1:10809")
        ],
        registry.Writes);
        Assert.Empty(registry.Deletes);
        Assert.Equal(1, registry.NotificationCount);
    }

    [Fact]
    public void RestoreOwnedSettings_RestoresValuesCapturedBeforeAutoConfigure()
    {
        var registry = new RecordingRegistryGateway(
            (InternetSettingsKey, "ProxyEnable", 1),
            (InternetSettingsKey, "ProxyServer", "corp.example:8080"));
        var manager = new SystemProxyManager(registry);
        manager.Apply(SystemProxyMode.AutoConfigure, 10809);
        registry.Writes.Clear();

        manager.RestoreOwnedSettings();

        Assert.Equal(
        [
            (InternetSettingsKey, "ProxyEnable", (object)1),
            (InternetSettingsKey, "ProxyServer", (object)"corp.example:8080")
        ],
        registry.Writes);
        Assert.Empty(registry.Deletes);
        Assert.Equal(2, registry.NotificationCount);
    }

    [Fact]
    public void RestoreOwnedSettings_DeletesValuesThatDidNotExistBeforeAutoConfigure()
    {
        var registry = new RecordingRegistryGateway();
        var manager = new SystemProxyManager(registry);
        manager.Apply(SystemProxyMode.AutoConfigure, 10809);
        registry.Writes.Clear();

        manager.RestoreOwnedSettings();

        Assert.Empty(registry.Writes);
        Assert.Equal(
        [
            (InternetSettingsKey, "ProxyEnable"),
            (InternetSettingsKey, "ProxyServer")
        ],
        registry.Deletes);
    }

    [Fact]
    public void Apply_AutoConfigureTwice_PreservesOriginalSnapshot()
    {
        var registry = new RecordingRegistryGateway(
            (InternetSettingsKey, "ProxyEnable", 0),
            (InternetSettingsKey, "ProxyServer", "original:3128"));
        var manager = new SystemProxyManager(registry);

        manager.Apply(SystemProxyMode.AutoConfigure, 10809);
        manager.Apply(SystemProxyMode.AutoConfigure, 11809);
        registry.Writes.Clear();
        manager.RestoreOwnedSettings();

        Assert.Contains((InternetSettingsKey, "ProxyEnable", (object)0), registry.Writes);
        Assert.Contains((InternetSettingsKey, "ProxyServer", (object)"original:3128"), registry.Writes);
    }

    [Fact]
    public void Apply_DoNotChange_DoesNotModifyRegistry()
    {
        var registry = new RecordingRegistryGateway();
        var manager = new SystemProxyManager(registry);

        manager.Apply(SystemProxyMode.DoNotChange, 10809);

        Assert.Empty(registry.Writes);
        Assert.Empty(registry.Deletes);
    }

    [Fact]
    public void Apply_UnsupportedMode_Throws()
    {
        var registry = new RecordingRegistryGateway();
        var manager = new SystemProxyManager(registry);

        Assert.Throws<InvalidOperationException>(() => manager.Apply((SystemProxyMode)999, 10809));
    }

    [Fact]
    public void SetEnabled_True_WritesQuotedProcessPath()
    {
        var registry = new RecordingRegistryGateway();
        var manager = new StartupManager(registry, () => @"C:\Program Files\A2Ray\A2Ray.exe");

        manager.SetEnabled(true);

        Assert.Equal([(RunKey, "A2Ray", (object)"\"C:\\Program Files\\A2Ray\\A2Ray.exe\"")], registry.Writes);
        Assert.Empty(registry.Deletes);
    }

    [Fact]
    public void SetEnabled_False_DeletesA2RayRunValue()
    {
        var registry = new RecordingRegistryGateway();
        var manager = new StartupManager(registry, () => @"C:\Program Files\A2Ray\A2Ray.exe");

        manager.SetEnabled(false);

        Assert.Empty(registry.Writes);
        Assert.Equal([(RunKey, "A2Ray")], registry.Deletes);
    }

    private sealed class RecordingRegistryGateway : IRegistryGateway
    {
        private readonly Dictionary<(string SubKey, string Name), object> _values = [];

        public RecordingRegistryGateway(params (string SubKey, string Name, object Value)[] values)
        {
            foreach (var value in values)
            {
                _values[(value.SubKey, value.Name)] = value.Value;
            }
        }

        public List<(string SubKey, string Name, object Value)> Writes { get; } = [];
        public List<(string SubKey, string Name)> Deletes { get; } = [];
        public int NotificationCount { get; private set; }

        public RegistryValue GetCurrentUserValue(string subKey, string name)
        {
            return _values.TryGetValue((subKey, name), out var value)
                ? new RegistryValue(true, value)
                : new RegistryValue(false, null);
        }

        public void SetCurrentUserValue(string subKey, string name, object value)
        {
            Writes.Add((subKey, name, value));
            _values[(subKey, name)] = value;
        }

        public void DeleteCurrentUserValue(string subKey, string name)
        {
            Deletes.Add((subKey, name));
            _values.Remove((subKey, name));
        }

        public void NotifyInternetSettingsChanged() => NotificationCount++;
    }
}
