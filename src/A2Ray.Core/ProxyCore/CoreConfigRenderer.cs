using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;

namespace A2Ray.Core.ProxyCore;

public static class CoreConfigRenderer
{
    public static string Render(ProxyNode node, AppSettings settings, int socksPort, int httpPort)
    {
        var outbound = new Dictionary<string, object?>
        {
            ["tag"] = "proxy",
            ["protocol"] = node.Protocol switch
            {
                ProxyProtocol.Shadowsocks => "shadowsocks",
                ProxyProtocol.Trojan => "trojan",
                ProxyProtocol.Vless => "vless",
                ProxyProtocol.Vmess => "vmess",
                _ => throw new InvalidOperationException("Unsupported proxy protocol.")
            },
            ["settings"] = new
            {
                vnext = new[]
                {
                    new
                    {
                        address = node.Host,
                        port = node.Port,
                        users = Array.Empty<object>()
                    }
                }
            }
        };

        var config = new
        {
            log = new { loglevel = "warning" },
            inbounds = new object[]
            {
                new { tag = "socks", port = socksPort, listen = "127.0.0.1", protocol = "socks" },
                new { tag = "http", port = httpPort, listen = "127.0.0.1", protocol = "http" }
            },
            outbounds = new object[]
            {
                outbound,
                new { tag = "direct", protocol = "freedom" },
                new { tag = "block", protocol = "blackhole" }
            },
            routing = RenderRouting(settings.Routing)
        };

        return JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
    }

    private static object RenderRouting(RoutingOptions routing)
    {
        var normalizedBlacklistRules = routing.UserBlacklistRules
            .Select(rule => rule.Trim())
            .ToArray();

        return routing.Mode switch
        {
            RouteMode.Global => new
            {
                domainStrategy = "AsIs",
                rules = new object[]
                {
                    new { type = "field", outboundTag = "proxy", network = "tcp,udp" }
                }
            },
            RouteMode.Blacklist => new
            {
                domainStrategy = normalizedBlacklistRules.Any(IsIpRule) ? "IPOnDemand" : "AsIs",
                rules = normalizedBlacklistRules
                    .Select(RenderBlacklistRule)
                    .Append(new Dictionary<string, object?>
                    {
                        ["type"] = "field",
                        ["outboundTag"] = "direct",
                        ["network"] = "tcp,udp"
                    })
                    .ToArray()
            },
            _ => new
            {
                domainStrategy = "IPIfNonMatch",
                rules = new object[]
                {
                    new { type = "field", outboundTag = "direct", domain = new[] { "geosite:cn" } },
                    new { type = "field", outboundTag = "direct", ip = new[] { "geoip:cn", "geoip:private" } }
                }
            }
        };
    }

    private static Dictionary<string, object?> RenderBlacklistRule(string rule)
    {
        var field = IsIpRule(rule) ? "ip" : "domain";
        return new Dictionary<string, object?>
        {
            ["type"] = "field",
            ["outboundTag"] = "proxy",
            [field] = new[] { field == "ip" ? rule : RenderBlacklistDomainRule(rule) }
        };
    }

    private static string RenderBlacklistDomainRule(string rule)
    {
        if (rule.StartsWith("domain:", StringComparison.Ordinal) ||
            rule.StartsWith("full:", StringComparison.Ordinal) ||
            rule.StartsWith("regexp:", StringComparison.Ordinal) ||
            rule.StartsWith("geosite:", StringComparison.Ordinal))
        {
            return rule;
        }

        if (rule.StartsWith("*.", StringComparison.Ordinal))
        {
            var escapedSuffix = string.Join("\\.", rule[2..].Split('.').Select(Regex.Escape));
            return $"regexp:^(.+\\.){escapedSuffix}$";
        }

        return $"full:{rule}";
    }

    private static bool IsIpRule(string rule)
    {
        var value = rule.Trim();
        if (value.StartsWith("domain:", StringComparison.Ordinal) ||
            value.StartsWith("full:", StringComparison.Ordinal) ||
            value.StartsWith("regexp:", StringComparison.Ordinal) ||
            value.StartsWith("geosite:", StringComparison.Ordinal))
        {
            return false;
        }

        BlacklistRule.Parse(value);

        if (IPAddress.TryParse(value, out _))
        {
            return true;
        }

        return value.Contains('/', StringComparison.Ordinal);
    }
}
