using System.Text;
using A2Ray.Core.Nodes;
using A2Ray.Core.Subscriptions;
using Xunit;

namespace A2Ray.Core.Tests.Subscriptions;

public sealed class SubscriptionParserTests
{
    [Fact]
    public void ParseNodes_DecodesBase64SubscriptionAndSkipsInvalidLines()
    {
        var links = string.Join('\n',
            "vless://user@example.com:443#US",
            "not-a-node",
            "trojan://pass@example.net:443#JP");
        var content = Convert.ToBase64String(Encoding.UTF8.GetBytes(links));

        var nodes = SubscriptionParser.ParseNodes(content, "sub-1");

        Assert.Equal(2, nodes.Count);
        Assert.Contains(nodes, node => node.Protocol == ProxyProtocol.Vless);
        Assert.Contains(nodes, node => node.Protocol == ProxyProtocol.Trojan);
    }

    [Fact]
    public void ParseNodes_RemovesDuplicateRawLinks()
    {
        var link = "vless://user@example.com:443#US";
        var content = string.Join('\n', link, link);

        var nodes = SubscriptionParser.ParseNodes(content, "sub-1");

        Assert.Single(nodes);
    }
}
