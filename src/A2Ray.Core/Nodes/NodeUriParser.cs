using System.Security.Cryptography;
using System.Text;

namespace A2Ray.Core.Nodes;

public static class NodeUriParser
{
    public static ProxyNode Parse(string rawLink, string subscriptionId)
    {
        if (string.IsNullOrWhiteSpace(rawLink))
        {
            throw new FormatException("Node link is empty.");
        }

        var trimmedLink = rawLink.Trim();
        if (!Uri.TryCreate(trimmedLink, UriKind.Absolute, out var uri))
        {
            throw new FormatException("Node link is not a valid URI.");
        }

        var protocol = uri.Scheme.ToLowerInvariant() switch
        {
            "vmess" => ProxyProtocol.Vmess,
            "vless" => ProxyProtocol.Vless,
            "trojan" => ProxyProtocol.Trojan,
            "ss" => ProxyProtocol.Shadowsocks,
            _ => throw new FormatException($"Unsupported node scheme: {uri.Scheme}.")
        };

        if (string.IsNullOrWhiteSpace(uri.Host) || uri.Port < 0)
        {
            throw new FormatException("Node link must include a host and port.");
        }

        var name = string.IsNullOrWhiteSpace(uri.Fragment)
            ? $"{protocol}-{uri.Host}:{uri.Port}"
            : Uri.UnescapeDataString(uri.Fragment.TrimStart('#'));

        return new ProxyNode(
            Id: StableId(trimmedLink),
            Name: name,
            Protocol: protocol,
            Host: uri.Host,
            Port: uri.Port,
            SubscriptionId: subscriptionId,
            RawLink: trimmedLink);
    }

    private static string StableId(string rawLink)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawLink));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
