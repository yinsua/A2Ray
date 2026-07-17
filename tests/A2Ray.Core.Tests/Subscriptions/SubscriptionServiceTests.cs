using System.Net;
using A2Ray.Core.Subscriptions;
using Xunit;

namespace A2Ray.Core.Tests.Subscriptions;

public sealed class SubscriptionServiceTests
{
    [Fact]
    public async Task UpdateAsync_FetchesAndParsesNodes()
    {
        var handler = new FakeHandler("vless://user@example.com:443#US");
        var service = new SubscriptionService(new HttpClient(handler));
        var subscription = new Subscription("sub-1", "Main", new Uri("https://example.com/sub"), null, "", 0);

        var result = await service.UpdateAsync(subscription, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Single(result.Nodes);
        Assert.Equal("US", result.Nodes[0].Name);
        Assert.Equal(1, result.Subscription.NodeCount);
    }

    [Fact]
    public async Task UpdateAsync_SanitizesHttpFailureMessage()
    {
        var handler = new FakeHandler("error", HttpStatusCode.BadGateway, "token=secret&url=https://private.example");
        var service = new SubscriptionService(new HttpClient(handler));
        var subscription = new Subscription("sub-1", "Main", new Uri("https://example.com/sub"), null, "", 0);

        var result = await service.UpdateAsync(subscription, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("HTTP 502", result.Subscription.StatusMessage);
    }

    [Fact]
    public async Task UpdateAsync_SanitizesTransportFailureMessage()
    {
        var handler = new ThrowingHandler(new HttpRequestException(
            "token=secret url=https://private.example/sub reason=connection details"));
        var service = new SubscriptionService(new HttpClient(handler));
        var subscription = new Subscription("sub-1", "Main", new Uri("https://example.com/sub"), null, "", 0);

        var result = await service.UpdateAsync(subscription, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("Request failed", result.Subscription.StatusMessage);
        Assert.DoesNotContain("secret", result.Subscription.StatusMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("private.example", result.Subscription.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateAsync_PropagatesCallerCancellation()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();
        var service = new SubscriptionService(new HttpClient(new FakeHandler("unused")));
        var subscription = new Subscription("sub-1", "Main", new Uri("https://example.com/sub"), null, "", 0);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.UpdateAsync(subscription, cancellationTokenSource.Token));
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly string _content;
        private readonly HttpStatusCode _statusCode;
        private readonly string? _reasonPhrase;

        public FakeHandler(string content, HttpStatusCode statusCode = HttpStatusCode.OK, string? reasonPhrase = null)
        {
            _content = content;
            _statusCode = statusCode;
            _reasonPhrase = reasonPhrase;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_content),
                ReasonPhrase = _reasonPhrase
            });
        }
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        private readonly Exception _exception;

        public ThrowingHandler(Exception exception)
        {
            _exception = exception;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromException<HttpResponseMessage>(_exception);
        }
    }
}
