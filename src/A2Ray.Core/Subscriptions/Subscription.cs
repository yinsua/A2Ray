namespace A2Ray.Core.Subscriptions;

public sealed record Subscription(
    string Id,
    string Name,
    Uri Url,
    DateTimeOffset? LastUpdatedAt,
    string StatusMessage,
    int NodeCount);
