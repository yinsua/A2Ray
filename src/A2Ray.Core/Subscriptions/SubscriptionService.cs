using A2Ray.Core.Nodes;
using A2Ray.Core.Geo;
using System.Net;

namespace A2Ray.Core.Subscriptions;

public sealed record SubscriptionUpdateResult(
    bool Success,
    Subscription Subscription,
    IReadOnlyList<ProxyNode> Nodes);

public sealed class SubscriptionService
{
    private readonly HttpClient _httpClient;
    private readonly GeoLocationCache? _geoLocationCache;
    private readonly IHostResolver? _hostResolver;

    public SubscriptionService(
        HttpClient httpClient,
        GeoLocationCache? geoLocationCache = null,
        IHostResolver? hostResolver = null)
    {
        _httpClient = httpClient;
        _geoLocationCache = geoLocationCache;
        _hostResolver = hostResolver;
    }

    public async Task<SubscriptionUpdateResult> UpdateAsync(
        Subscription subscription,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.GetAsync(subscription.Url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new SubscriptionUpdateResult(
                    false,
                    subscription with
                    {
                        StatusMessage = $"HTTP {(int)response.StatusCode}",
                        LastUpdatedAt = DateTimeOffset.UtcNow
                    },
                    Array.Empty<ProxyNode>());
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var nodes = SubscriptionParser.ParseNodes(content, subscription.Id);
            if (nodes.Count == 0)
            {
                return new SubscriptionUpdateResult(
                    false,
                    subscription with
                    {
                        LastUpdatedAt = DateTimeOffset.UtcNow,
                        StatusMessage = "No supported nodes found"
                    },
                    Array.Empty<ProxyNode>());
            }

            var enrichedNodes = await EnrichLocationsAsync(nodes, cancellationToken).ConfigureAwait(false);
            return new SubscriptionUpdateResult(
                true,
                subscription with
                {
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                    StatusMessage = "Updated",
                    NodeCount = enrichedNodes.Count
                },
                enrichedNodes);
        }
        catch (HttpRequestException) when (!cancellationToken.IsCancellationRequested)
        {
            return new SubscriptionUpdateResult(
                false,
                subscription with
                {
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                    StatusMessage = "Request failed"
                },
                Array.Empty<ProxyNode>());
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new SubscriptionUpdateResult(
                false,
                subscription with
                {
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                    StatusMessage = "Request failed"
                },
                Array.Empty<ProxyNode>());
        }
    }

    private async Task<IReadOnlyList<ProxyNode>> EnrichLocationsAsync(
        IReadOnlyList<ProxyNode> nodes,
        CancellationToken cancellationToken)
    {
        if (_geoLocationCache is null || _hostResolver is null)
        {
            return nodes;
        }

        var enriched = new ProxyNode[nodes.Count];
        for (var index = 0; index < nodes.Count; index++)
        {
            var node = nodes[index];
            try
            {
                var ipAddress = IPAddress.TryParse(node.Host, out var parsed)
                    ? parsed.ToString()
                    : await _hostResolver.ResolveAsync(node.Host, cancellationToken).ConfigureAwait(false);
                var location = string.IsNullOrWhiteSpace(ipAddress)
                    ? null
                    : await _geoLocationCache.GetOrLookupAsync(ipAddress, cancellationToken).ConfigureAwait(false);
                enriched[index] = node with { GeoLocation = location };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                enriched[index] = node;
            }
        }

        return enriched;
    }
}
