using System.Net;
using A2Ray.Core.Geo;
using Xunit;

namespace A2Ray.Core.Tests.Geo;

public sealed class HttpGeoLookupServiceTests
{
    [Fact]
    public async Task LookupAsync_ParsesCountryRegionCityAndAsn()
    {
        var json = """
        {
          "country_name": "United States",
          "region": "California",
          "city": "Los Angeles",
          "asn": "AS15169"
        }
        """;
        var service = new HttpGeoLookupService(
            new HttpClient(new FakeHandler(json)),
            ip => new Uri($"https://geo.test/{ip}.json"));

        var location = await service.LookupAsync("8.8.8.8", CancellationToken.None);

        Assert.NotNull(location);
        Assert.Equal("United States", location.Country);
        Assert.Equal("California", location.Region);
        Assert.Equal("Los Angeles", location.City);
        Assert.Equal("AS15169", location.Asn);
    }

    [Fact]
    public async Task LookupAsync_ReturnsNullForHttpFailure()
    {
        var service = new HttpGeoLookupService(
            new HttpClient(new FakeHandler("{}", HttpStatusCode.TooManyRequests)),
            ip => new Uri($"https://geo.test/{ip}.json"));

        var location = await service.LookupAsync("8.8.8.8", CancellationToken.None);

        Assert.Null(location);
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
