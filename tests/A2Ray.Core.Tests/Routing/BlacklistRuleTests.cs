using A2Ray.Core.Routing;
using Xunit;

namespace A2Ray.Core.Tests.Routing;

public sealed class BlacklistRuleTests
{
    [Fact]
    public void IsMatch_MatchesExactDomain()
    {
        var rule = BlacklistRule.Parse("example.com");

        Assert.True(rule.IsMatch("example.com"));
        Assert.False(rule.IsMatch("api.example.com"));
    }

    [Fact]
    public void IsMatch_MatchesWildcardDomain()
    {
        var rule = BlacklistRule.Parse("*.example.com");

        Assert.True(rule.IsMatch("api.example.com"));
        Assert.False(rule.IsMatch("example.net"));
    }

    [Fact]
    public void IsMatch_MatchesExactIp()
    {
        var rule = BlacklistRule.Parse("1.2.3.4");

        Assert.True(rule.IsMatch("1.2.3.4"));
        Assert.False(rule.IsMatch("1.2.3.5"));
    }

    [Fact]
    public void IsMatch_MatchesCidr()
    {
        var rule = BlacklistRule.Parse("1.2.3.0/24");

        Assert.True(rule.IsMatch("1.2.3.4"));
        Assert.False(rule.IsMatch("1.2.4.4"));
    }
}
