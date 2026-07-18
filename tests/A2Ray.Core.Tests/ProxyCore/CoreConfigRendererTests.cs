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
    public void Render_VmessUsesAuthenticatedVnextAndStreamSettings()
    {
        var node = new ProxyNode(
            "1", "VMess", ProxyProtocol.Vmess, "vmess.example", 443, "sub", "vmess://secret",
            Credential: "vmess-uuid", Encryption: "auto", AlterId: 0, Network: "ws", Path: "/proxy",
            HostHeader: "cdn.example", Security: "tls", ServerName: "sni.example");

        using var document = JsonDocument.Parse(CoreConfigRenderer.Render(node, AppSettings.Defaults, 10808, 10809));
        var outbound = document.RootElement.GetProperty("outbounds")[0];
        var user = outbound.GetProperty("settings").GetProperty("vnext")[0].GetProperty("users")[0];

        Assert.Equal("vmess-uuid", user.GetProperty("id").GetString());
        Assert.Equal(0, user.GetProperty("alterId").GetInt32());
        Assert.Equal("auto", user.GetProperty("security").GetString());
        Assert.Equal("ws", outbound.GetProperty("streamSettings").GetProperty("network").GetString());
        Assert.Equal("/proxy", outbound.GetProperty("streamSettings").GetProperty("wsSettings").GetProperty("path").GetString());
        Assert.Equal("cdn.example", outbound.GetProperty("streamSettings").GetProperty("wsSettings").GetProperty("headers").GetProperty("Host").GetString());
        Assert.Equal("sni.example", outbound.GetProperty("streamSettings").GetProperty("tlsSettings").GetProperty("serverName").GetString());
    }

    [Fact]
    public void Render_VlessUsesAuthenticatedVnextAndRealitySettings()
    {
        var node = new ProxyNode(
            "1", "VLESS", ProxyProtocol.Vless, "vless.example", 443, "sub", "vless://secret",
            Credential: "vless-uuid", Encryption: "none", Network: "tcp", Security: "reality",
            ServerName: "sni.example", Flow: "xtls-rprx-vision", Fingerprint: "chrome",
            PublicKey: "public-key", ShortId: "short-id");

        using var document = JsonDocument.Parse(CoreConfigRenderer.Render(node, AppSettings.Defaults, 10808, 10809));
        var outbound = document.RootElement.GetProperty("outbounds")[0];
        var user = outbound.GetProperty("settings").GetProperty("vnext")[0].GetProperty("users")[0];
        var reality = outbound.GetProperty("streamSettings").GetProperty("realitySettings");

        Assert.Equal("vless-uuid", user.GetProperty("id").GetString());
        Assert.Equal("none", user.GetProperty("encryption").GetString());
        Assert.Equal("xtls-rprx-vision", user.GetProperty("flow").GetString());
        Assert.Equal("public-key", reality.GetProperty("publicKey").GetString());
        Assert.Equal("short-id", reality.GetProperty("shortId").GetString());
        Assert.Equal("chrome", reality.GetProperty("fingerprint").GetString());
    }

    [Theory]
    [InlineData(ProxyProtocol.Trojan, "trojan", "password")]
    [InlineData(ProxyProtocol.Shadowsocks, "shadowsocks", "password")]
    public void Render_ServerProtocolsUseProtocolSpecificServerShape(
        ProxyProtocol protocol,
        string expectedProtocol,
        string passwordProperty)
    {
        var node = new ProxyNode(
            "1", "Server", protocol, "server.example", 8443, "sub", $"{expectedProtocol}://secret",
            Credential: "server-password", Encryption: protocol == ProxyProtocol.Shadowsocks ? "aes-256-gcm" : null,
            Security: protocol == ProxyProtocol.Trojan ? "tls" : null);

        var json = CoreConfigRenderer.Render(node, AppSettings.Defaults, 10808, 10809);
        using var document = JsonDocument.Parse(json);
        var outbound = document.RootElement.GetProperty("outbounds")[0];
        var server = outbound.GetProperty("settings").GetProperty("servers")[0];

        Assert.Equal(expectedProtocol, outbound.GetProperty("protocol").GetString());
        Assert.Equal("server.example", server.GetProperty("address").GetString());
        Assert.Equal(8443, server.GetProperty("port").GetInt32());
        Assert.Equal("server-password", server.GetProperty(passwordProperty).GetString());
        if (protocol == ProxyProtocol.Shadowsocks)
        {
            Assert.Equal("aes-256-gcm", server.GetProperty("method").GetString());
        }

        Assert.DoesNotContain(node.RawLink, json, StringComparison.Ordinal);
    }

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
    public void Render_BlacklistRoutesUnmatchedTrafficDirect()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Blacklist, new[] { "domain:blocked.example" })
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var routing = document.RootElement.GetProperty("routing");

        Assert.Equal("AsIs", routing.GetProperty("domainStrategy").GetString());
        var rules = routing.GetProperty("rules");
        Assert.Equal(2, rules.GetArrayLength());
        Assert.Equal("proxy", rules[0].GetProperty("outboundTag").GetString());
        Assert.Equal("domain:blocked.example", rules[0].GetProperty("domain")[0].GetString());
        Assert.Equal("direct", rules[1].GetProperty("outboundTag").GetString());
        Assert.Equal("tcp,udp", rules[1].GetProperty("network").GetString());
    }

    [Theory]
    [InlineData("domain:blocked.example")]
    [InlineData("full:exact.example")]
    [InlineData("regexp:^sub\\.example$")]
    [InlineData("geosite:cn")]
    public void Render_BlacklistPreservesAdvancedDomainRules(string advancedRule)
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Blacklist, new[] { advancedRule })
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var rule = document.RootElement.GetProperty("routing").GetProperty("rules")[0];

        Assert.Equal(advancedRule, rule.GetProperty("domain")[0].GetString());
    }

    [Fact]
    public void Render_BlacklistPreservesRegexpRuleContainingSlash()
    {
        const string regexpRule = "regexp:^api/foo$";
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Blacklist, new[] { regexpRule })
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var rule = document.RootElement.GetProperty("routing").GetProperty("rules")[0];

        Assert.Equal(regexpRule, rule.GetProperty("domain")[0].GetString());
    }

    [Fact]
    public void Render_BlacklistTranslatesDomainRulesAndSeparatesIpRules()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(
                RouteMode.Blacklist,
                new[] { "example.com", "domain:blocked.example", "*.wild.example", "1.2.3.4", "10.0.0.0/8" })
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var routing = document.RootElement.GetProperty("routing");
        var rules = routing.GetProperty("rules");

        Assert.Equal("IPOnDemand", routing.GetProperty("domainStrategy").GetString());
        Assert.Equal("full:example.com", rules[0].GetProperty("domain")[0].GetString());
        Assert.False(rules[0].TryGetProperty("ip", out _));
        Assert.Equal("domain:blocked.example", rules[1].GetProperty("domain")[0].GetString());
        Assert.False(rules[1].TryGetProperty("ip", out _));
        Assert.Equal("regexp:^(.+\\.)wild\\.example$", rules[2].GetProperty("domain")[0].GetString());
        Assert.False(rules[2].TryGetProperty("ip", out _));
        Assert.Equal("1.2.3.4", rules[3].GetProperty("ip")[0].GetString());
        Assert.False(rules[3].TryGetProperty("domain", out _));
        Assert.Equal("10.0.0.0/8", rules[4].GetProperty("ip")[0].GetString());
        Assert.False(rules[4].TryGetProperty("domain", out _));
        Assert.Equal("direct", rules[5].GetProperty("outboundTag").GetString());
        Assert.Equal("tcp,udp", rules[5].GetProperty("network").GetString());
    }

    [Fact]
    public void Render_BlacklistTrimsRulesBeforeClassificationAndRendering()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(
                RouteMode.Blacklist,
                new[] { " 1.2.3.4 ", " 10.0.0.0/8 ", " example.com " })
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);
        var rules = document.RootElement.GetProperty("routing").GetProperty("rules");

        Assert.Equal("1.2.3.4", rules[0].GetProperty("ip")[0].GetString());
        Assert.Equal("10.0.0.0/8", rules[1].GetProperty("ip")[0].GetString());
        Assert.Equal("full:example.com", rules[2].GetProperty("domain")[0].GetString());
    }

    [Theory]
    [InlineData("1.2.3.4/33")]
    [InlineData("1.2.3.4/not-a-prefix")]
    public void Render_BlacklistRejectsInvalidCidrRules(string invalidRule)
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Blacklist, new[] { invalidRule })
        };

        Assert.Throws<ArgumentException>(() => CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809));
    }
}
