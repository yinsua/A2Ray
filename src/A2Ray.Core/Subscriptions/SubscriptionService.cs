using A2Ray.Core.Nodes;

namespace A2Ray.Core.Subscriptions;

public sealed record SubscriptionUpdateResult(
    bool Success,
    Subscription Subscription,
    IReadOnlyList<ProxyNode> Nodes);

public sealed class SubscriptionService
{
    private readonly HttpClient _httpClient;

    public SubscriptionService(HttpClient httpClient)
    {
        _httpClient = httpClient;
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
            return new SubscriptionUpdateResult(
                true,
                subscription with
                {
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                    StatusMessage = "Updated",
                    NodeCount = nodes.Count
                },
                nodes);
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
}
