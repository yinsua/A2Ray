using System.Text.Json;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Routing;
using Xunit;

namespace A2Ray.Core.Tests.ProxyCore;

public sealed class CoreConfigRendererTests
{
    [Fact]
    public void Render_IncludesInboundPortsAndSelectedNode()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

        var json = CoreConfigRenderer.Render(node, AppSettings.Defaults, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);

        Assert.Contains("10808", json, StringComparison.Ordinal);
        Assert.Contains("10809", json, StringComparison.Ordinal);
        Assert.Contains("example.com", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_UsesGlobalRoutingWhenConfigured()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Global, Array.Empty<string>())
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);

        Assert.Contains("\"domainStrategy\"", json, StringComparison.Ordinal);
        Assert.Contains("\"proxy\"", json, StringComparison.Ordinal);
    }
}
