using System.Net;

namespace A2Ray.Core.Routing;

public sealed class BlacklistRule
{
    private readonly string _raw;
    private readonly string _kind;
    private readonly IPAddress? _network;
    private readonly int _prefixLength;

    private BlacklistRule(string raw, string kind, IPAddress? network = null, int prefixLength = 0)
    {
        _raw = raw;
        _kind = kind;
        _network = network;
        _prefixLength = prefixLength;
    }

    public static BlacklistRule Parse(string raw)
    {
        var value = raw.Trim();
        if (value.Contains('/', StringComparison.Ordinal))
        {
            var parts = value.Split('/');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var network))
            {
                throw new ArgumentException($"Invalid CIDR rule '{value}': expected an address and one prefix length.", nameof(raw));
            }

            if (!int.TryParse(parts[1], out var prefixLength))
            {
                throw new ArgumentException($"Invalid CIDR rule '{value}': prefix length must be a number.", nameof(raw));
            }

            var maxPrefixLength = network.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128;
            if (prefixLength < 0 || prefixLength > maxPrefixLength)
            {
                throw new ArgumentException($"Invalid CIDR rule '{value}': prefix length must be between 0 and {maxPrefixLength} for this address family.", nameof(raw));
            }

            return new BlacklistRule(value, "cidr", network, prefixLength);
        }

        if (IPAddress.TryParse(value, out var ip))
        {
            return new BlacklistRule(value, "ip", ip);
        }

        if (value.StartsWith("*.", StringComparison.Ordinal))
        {
            return new BlacklistRule(value[2..], "wildcard-domain");
        }

        return new BlacklistRule(value, "domain");
    }

    public bool IsMatch(string hostOrIp)
    {
        var value = hostOrIp.Trim();
        return _kind switch
        {
            "domain" => string.Equals(value, _raw, StringComparison.OrdinalIgnoreCase),
            "wildcard-domain" => value.EndsWith("." + _raw, StringComparison.OrdinalIgnoreCase),
            "ip" => IPAddress.TryParse(value, out var ip) && ip.Equals(_network),
            "cidr" => IPAddress.TryParse(value, out var ip) && IsInCidr(ip),
            _ => false
        };
    }

    private bool IsInCidr(IPAddress address)
    {
        var addressBytes = address.GetAddressBytes();
        var networkBytes = _network!.GetAddressBytes();
        if (addressBytes.Length != networkBytes.Length)
        {
            return false;
        }

        var fullBytes = _prefixLength / 8;
        var remainingBits = _prefixLength % 8;

        for (var i = 0; i < fullBytes; i++)
        {
            if (addressBytes[i] != networkBytes[i])
            {
                return false;
            }
        }

        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (addressBytes[fullBytes] & mask) == (networkBytes[fullBytes] & mask);
    }
}
