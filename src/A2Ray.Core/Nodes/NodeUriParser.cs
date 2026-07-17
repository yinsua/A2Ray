using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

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
        var schemeSeparator = trimmedLink.IndexOf("://", StringComparison.Ordinal);
        if (schemeSeparator <= 0)
        {
            throw new FormatException("Node link is not a valid URI.");
        }

        var scheme = trimmedLink[..schemeSeparator];
        var protocol = scheme.ToLowerInvariant() switch
        {
            "vmess" => ProxyProtocol.Vmess,
            "vless" => ProxyProtocol.Vless,
            "trojan" => ProxyProtocol.Trojan,
            "ss" => ProxyProtocol.Shadowsocks,
            _ => throw new FormatException($"Unsupported node scheme: {scheme}.")
        };

        if (!Uri.TryCreate(trimmedLink, UriKind.Absolute, out var uri)
            || string.IsNullOrWhiteSpace(uri.Host)
            || uri.Port is < 1 or > 65535)
        {
            return protocol switch
            {
                ProxyProtocol.Vmess => ParseVmessPayload(trimmedLink, subscriptionId),
                ProxyProtocol.Shadowsocks => ParseLegacyShadowsocksPayload(trimmedLink, subscriptionId),
                _ => throw new FormatException("Node link must include a host and port.")
            };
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

    private static ProxyNode ParseVmessPayload(string rawLink, string subscriptionId)
    {
        var payload = GetPayload(rawLink);
        try
        {
            using var document = JsonDocument.Parse(DecodeBase64(payload));
            var root = document.RootElement;
            var host = root.GetProperty("add").GetString();
            var port = ReadPort(root.GetProperty("port"));
            if (string.IsNullOrWhiteSpace(host))
            {
                throw new FormatException("VMess payload must include a host.");
            }

            var name = root.TryGetProperty("ps", out var nameElement)
                ? nameElement.GetString()
                : null;
            return CreateNode(rawLink, subscriptionId, ProxyProtocol.Vmess, host, port, name);
        }
        catch (JsonException exception)
        {
            throw new FormatException("VMess payload is not valid JSON.", exception);
        }
        catch (KeyNotFoundException exception)
        {
            throw new FormatException("VMess payload must include host and port.", exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new FormatException("VMess payload contains invalid field types.", exception);
        }
    }

    private static ProxyNode ParseLegacyShadowsocksPayload(string rawLink, string subscriptionId)
    {
        var payload = GetPayload(rawLink);
        var decoded = DecodeBase64(payload);
        var separator = decoded.LastIndexOf('@');
        if (separator < 0 || !TryParseHostAndPort(decoded[(separator + 1)..], out var host, out var port))
        {
            throw new FormatException("Legacy Shadowsocks payload must include host and port.");
        }

        var fragment = GetFragment(rawLink);
        return CreateNode(rawLink, subscriptionId, ProxyProtocol.Shadowsocks, host, port, fragment);
    }

    private static ProxyNode CreateNode(
        string rawLink,
        string subscriptionId,
        ProxyProtocol protocol,
        string host,
        int port,
        string? name)
    {
        return new ProxyNode(
            Id: StableId(rawLink),
            Name: string.IsNullOrWhiteSpace(name) ? $"{protocol}-{host}:{port}" : Uri.UnescapeDataString(name),
            Protocol: protocol,
            Host: host,
            Port: port,
            SubscriptionId: subscriptionId,
            RawLink: rawLink);
    }

    private static string GetPayload(string rawLink)
    {
        var payloadStart = rawLink.IndexOf("://", StringComparison.Ordinal) + 3;
        var payload = rawLink[payloadStart..];
        var fragmentStart = payload.IndexOf('#');
        return fragmentStart < 0 ? payload : payload[..fragmentStart];
    }

    private static string? GetFragment(string rawLink)
    {
        var fragmentStart = rawLink.IndexOf('#');
        return fragmentStart < 0 ? null : Uri.UnescapeDataString(rawLink[(fragmentStart + 1)..]);
    }

    private static string DecodeBase64(string payload)
    {
        var normalized = Uri.UnescapeDataString(payload.Trim()).Replace('-', '+').Replace('_', '/');
        normalized = normalized.PadRight(normalized.Length + (4 - normalized.Length % 4) % 4, '=');
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
        }
        catch (FormatException exception)
        {
            throw new FormatException("Node payload is not valid Base64.", exception);
        }
    }

    private static int ReadPort(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
        {
            return ValidatePort(number);
        }

        if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out var textPort))
        {
            return ValidatePort(textPort);
        }

        throw new FormatException("Node port is invalid.");
    }

    private static int ValidatePort(int port)
    {
        if (port is < 1 or > 65535)
        {
            throw new FormatException("Node port is invalid.");
        }

        return port;
    }

    private static bool TryParseHostAndPort(string hostAndPort, out string host, out int port)
    {
        if (Uri.TryCreate($"tcp://{hostAndPort}", UriKind.Absolute, out var uri)
            && !string.IsNullOrWhiteSpace(uri.Host)
            && uri.Port > 0)
        {
            host = uri.Host;
            port = uri.Port;
            return true;
        }

        host = string.Empty;
        port = 0;
        return false;
    }

    private static string StableId(string rawLink)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawLink));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
