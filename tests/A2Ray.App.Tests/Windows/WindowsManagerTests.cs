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
        var registry = new RecordingRegistryGateway();
        var manager = new SystemProxyManager(registry);

        manager.Apply(SystemProxyMode.AutoConfigure, 10809);

        Assert.Equal(
        [
            (InternetSettingsKey, "ProxyEnable", (object)1),
            (InternetSettingsKey, "ProxyServer", (object)"127.0.0.1:10809")
        ],
        registry.Writes);
        Assert.Empty(registry.Deletes);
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
        public List<(string SubKey, string Name, object Value)> Writes { get; } = [];
        public List<(string SubKey, string Name)> Deletes { get; } = [];

        public void SetCurrentUserValue(string subKey, string name, object value)
        {
            Writes.Add((subKey, name, value));
        }

        public void DeleteCurrentUserValue(string subKey, string name)
        {
            Deletes.Add((subKey, name));
        }
    }
}
