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

        var authority = trimmedLink[(schemeSeparator + 3)..].Split(['?', '#'], 2)[0];
        if (protocol == ProxyProtocol.Vmess && !authority.Contains('@', StringComparison.Ordinal))
        {
            return ParseVmessPayload(trimmedLink, subscriptionId);
        }

        if (protocol == ProxyProtocol.Shadowsocks && !authority.Contains('@', StringComparison.Ordinal))
        {
            return ParseLegacyShadowsocksPayload(trimmedLink, subscriptionId);
        }

        if (!Uri.TryCreate(trimmedLink, UriKind.Absolute, out var uri)
            || string.IsNullOrWhiteSpace(uri.Host)
            || uri.Port is < 1 or > 65535)
        {
            throw new FormatException("Node link must include a host and port.");
        }

        var name = string.IsNullOrWhiteSpace(uri.Fragment)
            ? $"{protocol}-{uri.Host}:{uri.Port}"
            : Uri.UnescapeDataString(uri.Fragment.TrimStart('#'));

        var query = ParseQuery(uri.Query);
        var credential = Uri.UnescapeDataString(uri.UserInfo);
        string? encryption = GetQuery(query, "encryption");
        if (protocol == ProxyProtocol.Shadowsocks)
        {
            (encryption, credential) = ParseShadowsocksCredential(credential);
        }

        return CreateNode(
            trimmedLink,
            subscriptionId,
            protocol,
            uri.Host,
            uri.Port,
            name,
            credential,
            encryption,
            network: GetQuery(query, "type") ?? "tcp",
            path: GetQuery(query, "path") ?? GetQuery(query, "serviceName"),
            hostHeader: GetQuery(query, "host"),
            security: GetQuery(query, "security"),
            serverName: GetQuery(query, "sni"),
            flow: GetQuery(query, "flow"),
            fingerprint: GetQuery(query, "fp"),
            publicKey: GetQuery(query, "pbk"),
            shortId: GetQuery(query, "sid"));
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
            return CreateNode(
                rawLink,
                subscriptionId,
                ProxyProtocol.Vmess,
                host,
                port,
                name,
                credential: ReadOptionalString(root, "id"),
                encryption: ReadOptionalString(root, "scy") ?? "auto",
                alterId: ReadOptionalInt(root, "aid"),
                network: ReadOptionalString(root, "net") ?? "tcp",
                path: ReadOptionalString(root, "path"),
                hostHeader: ReadOptionalString(root, "host"),
                security: ReadOptionalString(root, "tls"),
                serverName: ReadOptionalString(root, "sni"));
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
        var (method, password) = ParseShadowsocksCredential(decoded[..separator]);
        return CreateNode(
            rawLink,
            subscriptionId,
            ProxyProtocol.Shadowsocks,
            host,
            port,
            fragment,
            credential: password,
            encryption: method);
    }

    private static ProxyNode CreateNode(
        string rawLink,
        string subscriptionId,
        ProxyProtocol protocol,
        string host,
        int port,
        string? name,
        string? credential = null,
        string? encryption = null,
        int alterId = 0,
        string network = "tcp",
        string? path = null,
        string? hostHeader = null,
        string? security = null,
        string? serverName = null,
        string? flow = null,
        string? fingerprint = null,
        string? publicKey = null,
        string? shortId = null)
    {
        return new ProxyNode(
            Id: StableId(rawLink),
            Name: string.IsNullOrWhiteSpace(name) ? $"{protocol}-{host}:{port}" : Uri.UnescapeDataString(name),
            Protocol: protocol,
            Host: host,
            Port: port,
            SubscriptionId: subscriptionId,
            RawLink: rawLink,
            Credential: credential,
            Encryption: encryption,
            AlterId: alterId,
            Network: network,
            Path: path,
            HostHeader: hostHeader,
            Security: security,
            ServerName: serverName,
            Flow: flow,
            Fingerprint: fingerprint,
            PublicKey: publicKey,
            ShortId: shortId);
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            values[Uri.UnescapeDataString(pair[0])] = pair.Length == 2
                ? Uri.UnescapeDataString(pair[1])
                : string.Empty;
        }

        return values;
    }

    private static string? GetQuery(IReadOnlyDictionary<string, string> query, string key)
    {
        return query.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    private static (string Method, string Password) ParseShadowsocksCredential(string encodedCredential)
    {
        var decoded = encodedCredential.Contains(':', StringComparison.Ordinal)
            ? encodedCredential
            : DecodeBase64(encodedCredential);
        var separator = decoded.IndexOf(':');
        if (separator <= 0 || separator == decoded.Length - 1)
        {
            throw new FormatException("Shadowsocks credentials must include a method and password.");
        }

        return (decoded[..separator], decoded[(separator + 1)..]);
    }

    private static string? ReadOptionalString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var element))
        {
            return null;
        }

        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null
        };
    }

    private static int ReadOptionalInt(JsonElement root, string propertyName)
    {
        var value = ReadOptionalString(root, propertyName);
        return int.TryParse(value, out var parsed) ? parsed : 0;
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
