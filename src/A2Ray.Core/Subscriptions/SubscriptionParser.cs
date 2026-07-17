using System.Text;
using A2Ray.Core.Nodes;

namespace A2Ray.Core.Subscriptions;

public static class SubscriptionParser
{
    public static IReadOnlyList<ProxyNode> ParseNodes(string content, string subscriptionId)
    {
        var text = TryDecodeBase64(content) ?? content;
        var nodes = new List<ProxyNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var raw = line.Trim();
            if (!seen.Add(raw))
            {
                continue;
            }

            try
            {
                nodes.Add(NodeUriParser.Parse(raw, subscriptionId));
            }
            catch (FormatException)
            {
                continue;
            }
        }

        return nodes;
    }

    private static string? TryDecodeBase64(string content)
    {
        try
        {
            var normalized = content.Trim();
            var padding = normalized.Length % 4;
            if (padding > 0)
            {
                normalized = normalized.PadRight(normalized.Length + 4 - padding, '=');
            }

            var bytes = Convert.FromBase64String(normalized);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
