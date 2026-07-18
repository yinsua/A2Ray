using System.Text;
using A2Ray.Core.Nodes;
using Xunit;

namespace A2Ray.Core.Tests.Nodes;

public sealed class NodeUriParserTests
{
    [Fact]
    public void ParseVlessUri_ReturnsNode()
    {
        var node = NodeUriParser.Parse(
            "vless://user-1@example.com:443?security=tls&type=tcp#US-California",
            "sub-1");

        Assert.Equal(ProxyProtocol.Vless, node.Protocol);
        Assert.Equal("example.com", node.Host);
        Assert.Equal(443, node.Port);
        Assert.Equal("US-California", node.Name);
        Assert.Equal("sub-1", node.SubscriptionId);
        Assert.Equal("user-1", node.Credential);
        Assert.Equal("tls", node.Security);
        Assert.Equal("tcp", node.Network);
    }

    [Fact]
    public void ParseTrojanUri_ReturnsNode()
    {
        var node = NodeUriParser.Parse(
            "trojan://password@example.net:8443?security=tls#Japan-Tokyo",
            "sub-1");

        Assert.Equal(ProxyProtocol.Trojan, node.Protocol);
        Assert.Equal("example.net", node.Host);
        Assert.Equal(8443, node.Port);
        Assert.Equal("Japan-Tokyo", node.Name);
        Assert.Equal("password", node.Credential);
        Assert.Equal("tls", node.Security);
    }

    [Fact]
    public void ParseShadowsocksUri_ReturnsNode()
    {
        var node = NodeUriParser.Parse(
            "ss://YWVzLTI1Ni1nY206cGFzcw@example.org:8388#Singapore",
            "sub-1");

        Assert.Equal(ProxyProtocol.Shadowsocks, node.Protocol);
        Assert.Equal("example.org", node.Host);
        Assert.Equal(8388, node.Port);
        Assert.Equal("Singapore", node.Name);
        Assert.Equal("aes-256-gcm", node.Encryption);
        Assert.Equal("pass", node.Credential);
    }

    [Fact]
    public void ParseStandardVmessLink_DecodesJsonPayload()
    {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            "{\"ps\":\"US-California\",\"add\":\"vmess.example.com\",\"port\":\"443\",\"id\":\"uuid-1\",\"aid\":\"0\",\"scy\":\"auto\",\"net\":\"ws\",\"path\":\"/proxy\",\"host\":\"cdn.example.com\",\"tls\":\"tls\",\"sni\":\"edge.example.com\"}"));

        var node = NodeUriParser.Parse($"vmess://{payload}", "sub-1");

        Assert.Equal(ProxyProtocol.Vmess, node.Protocol);
        Assert.Equal("vmess.example.com", node.Host);
        Assert.Equal(443, node.Port);
        Assert.Equal("US-California", node.Name);
        Assert.Equal("uuid-1", node.Credential);
        Assert.Equal("auto", node.Encryption);
        Assert.Equal("ws", node.Network);
        Assert.Equal("/proxy", node.Path);
        Assert.Equal("cdn.example.com", node.HostHeader);
        Assert.Equal("tls", node.Security);
        Assert.Equal("edge.example.com", node.ServerName);
    }

    [Fact]
    public void ParseLegacyShadowsocksLink_DecodesPayloadAndFragmentName()
    {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            "aes-256-gcm:password@example.org:8388"));

        var node = NodeUriParser.Parse($"ss://{payload}#Singapore", "sub-1");

        Assert.Equal(ProxyProtocol.Shadowsocks, node.Protocol);
        Assert.Equal("example.org", node.Host);
        Assert.Equal(8388, node.Port);
        Assert.Equal("Singapore", node.Name);
        Assert.Equal("aes-256-gcm", node.Encryption);
        Assert.Equal("password", node.Credential);
    }

    [Fact]
    public void ParseVlessRealityUri_CapturesTransportSecurityFields()
    {
        var node = NodeUriParser.Parse(
            "vless://uuid-secret@example.com:443?encryption=none&flow=xtls-rprx-vision&type=ws&path=%2Fedge&host=cdn.example.com&security=reality&sni=server.example.com&fp=chrome&pbk=public-key&sid=short-id#Reality",
            "sub-1");

        Assert.Equal("uuid-secret", node.Credential);
        Assert.Equal("none", node.Encryption);
        Assert.Equal("xtls-rprx-vision", node.Flow);
        Assert.Equal("ws", node.Network);
        Assert.Equal("/edge", node.Path);
        Assert.Equal("cdn.example.com", node.HostHeader);
        Assert.Equal("reality", node.Security);
        Assert.Equal("server.example.com", node.ServerName);
        Assert.Equal("chrome", node.Fingerprint);
        Assert.Equal("public-key", node.PublicKey);
        Assert.Equal("short-id", node.ShortId);
    }

    [Fact]
    public void ParseMalformedLink_DoesNotExposeCredentialInError()
    {
        const string secret = "top-secret-password";

        var exception = Assert.Throws<FormatException>(() => NodeUriParser.Parse(
            $"trojan://{secret}@example.com:0#Broken",
            "sub-1"));

        Assert.DoesNotContain(secret, exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ParseVlessUriWithPortZero_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => NodeUriParser.Parse(
            "vless://user@example.com:0#US",
            "sub-1"));
    }
}
