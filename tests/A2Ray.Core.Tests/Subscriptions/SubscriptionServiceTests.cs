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
    public async Task UpdateAsync_ReturnsFailureMessageForHttpError()
    {
        var handler = new FakeHandler("error", HttpStatusCode.BadGateway);
        var service = new SubscriptionService(new HttpClient(handler));
        var subscription = new Subscription("sub-1", "Main", new Uri("https://example.com/sub"), null, "", 0);

        var result = await service.UpdateAsync(subscription, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("502", result.Subscription.StatusMessage, StringComparison.Ordinal);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly string _content;
        private readonly HttpStatusCode _statusCode;

        public FakeHandler(string content, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            _content = content;
            _statusCode = statusCode;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_content)
            });
        }
    }
}
