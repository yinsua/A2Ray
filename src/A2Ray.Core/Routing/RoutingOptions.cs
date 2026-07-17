namespace A2Ray.Core.Routing;

public sealed record RoutingOptions(RouteMode Mode, IReadOnlyList<string> UserBlacklistRules);
