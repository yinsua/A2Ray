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

    [Theory]
    [InlineData("1.2.3.0/")]
    [InlineData("1.2.3.0/24/1")]
    [InlineData("1.2.3.0/not-a-prefix")]
    [InlineData("1.2.3.0/33")]
    [InlineData("2001:db8::/129")]
    public void Parse_RejectsMalformedCidr(string raw)
    {
        var exception = Assert.Throws<ArgumentException>(() => BlacklistRule.Parse(raw));

        Assert.Contains("CIDR", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
