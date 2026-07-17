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
    }

    [Fact]
    public void ParseStandardVmessLink_DecodesJsonPayload()
    {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            "{\"ps\":\"US-California\",\"add\":\"vmess.example.com\",\"port\":\"443\"}"));

        var node = NodeUriParser.Parse($"vmess://{payload}", "sub-1");

        Assert.Equal(ProxyProtocol.Vmess, node.Protocol);
        Assert.Equal("vmess.example.com", node.Host);
        Assert.Equal(443, node.Port);
        Assert.Equal("US-California", node.Name);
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
    }

    [Fact]
    public void ParseVlessUriWithPortZero_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => NodeUriParser.Parse(
            "vless://user@example.com:0#US",
            "sub-1"));
    }
}
