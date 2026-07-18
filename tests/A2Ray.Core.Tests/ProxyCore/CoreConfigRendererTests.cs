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
    public void Render_IncludesInboundPortsAndSelectedNodeWithoutRawLink()
    {
        const string rawLink = "vless://user@example.com:443#US";
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", rawLink);

        var json = CoreConfigRenderer.Render(node, AppSettings.Defaults, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var inbounds = root.GetProperty("inbounds");
        Assert.Equal(10808, inbounds[0].GetProperty("port").GetInt32());
        Assert.Equal(10809, inbounds[1].GetProperty("port").GetInt32());
        Assert.Equal("example.com", root.GetProperty("outbounds")[0].GetProperty("settings").GetProperty("vnext")[0].GetProperty("address").GetString());
        Assert.DoesNotContain(rawLink, json, StringComparison.Ordinal);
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
        using var document = JsonDocument.Parse(json);
        var routing = document.RootElement.GetProperty("routing");

        Assert.Equal("AsIs", routing.GetProperty("domainStrategy").GetString());
        Assert.Equal("proxy", routing.GetProperty("rules")[0].GetProperty("outboundTag").GetString());
        Assert.Equal("tcp,udp", routing.GetProperty("rules")[0].GetProperty("network").GetString());
    }

    [Fact]
    public void Render_UsesDirectRulesForBypassMainlandRouting()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

        var json = CoreConfigRenderer.Render(node, AppSettings.Defaults, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var routing = document.RootElement.GetProperty("routing");

        Assert.Equal("IPIfNonMatch", routing.GetProperty("domainStrategy").GetString());
        var rules = routing.GetProperty("rules");
        Assert.Equal("direct", rules[0].GetProperty("outboundTag").GetString());
        Assert.Equal("geosite:cn", rules[0].GetProperty("domain")[0].GetString());
        Assert.Equal("direct", rules[1].GetProperty("outboundTag").GetString());
        Assert.Equal("geoip:cn", rules[1].GetProperty("ip")[0].GetString());
        Assert.Equal("geoip:private", rules[1].GetProperty("ip")[1].GetString());
    }

    [Fact]
    public void Render_UsesProxyRulesForBlacklistRouting()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Blacklist, new[] { "domain:blocked.example", "full:other.example" })
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var routing = document.RootElement.GetProperty("routing");

        Assert.Equal("AsIs", routing.GetProperty("domainStrategy").GetString());
        var rules = routing.GetProperty("rules");
        Assert.Equal("proxy", rules[0].GetProperty("outboundTag").GetString());
        Assert.Equal("domain:blocked.example", rules[0].GetProperty("domain")[0].GetString());
        Assert.Equal("proxy", rules[1].GetProperty("outboundTag").GetString());
        Assert.Equal("full:other.example", rules[1].GetProperty("domain")[0].GetString());
    }
}
