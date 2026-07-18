using System.ComponentModel;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using Xunit;

namespace A2Ray.Core.Tests.ProxyCore;

public sealed class ProxyCoreProcessRunnerTests
{
    [Fact]
    public async Task StartAsync_WritesFilenameOnlyConfigBeforeLaunchingCore()
    {
        var configFileName = $"a2ray-{Guid.NewGuid():N}.json";
        var runner = new ProxyCoreProcessRunner("missing-proxy-core.exe", configFileName);
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

        try
        {
            await Assert.ThrowsAsync<Win32Exception>(() => runner.StartAsync(node, AppSettings.Defaults, CancellationToken.None));

            Assert.True(File.Exists(configFileName));
        }
        finally
        {
            File.Delete(configFileName);
        }
    }
}
