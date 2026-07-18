using A2Ray.Core.Diagnostics;
using Xunit;

namespace A2Ray.Core.Tests.Diagnostics;

public sealed class LogSanitizerTests
{
    [Fact]
    public void Redact_HidesSubscriptionQueryTokens()
    {
        var redacted = LogSanitizer.Redact("https://example.com/sub?token=secret-value");

        Assert.DoesNotContain("secret-value", redacted, StringComparison.Ordinal);
        Assert.Contains("token=***", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_HidesProxyUserInfo()
    {
        var redacted = LogSanitizer.Redact("vless://user-secret@example.com:443#US");

        Assert.DoesNotContain("user-secret", redacted, StringComparison.Ordinal);
        Assert.Contains("vless://***@example.com", redacted, StringComparison.Ordinal);
    }
}
