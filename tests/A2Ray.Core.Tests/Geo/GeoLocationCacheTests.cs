using A2Ray.Core.Geo;
using Xunit;

namespace A2Ray.Core.Tests.Geo;

public sealed class GeoLocationCacheTests
{
    [Fact]
    public async Task GetOrLookupAsync_CachesSuccessfulLookup()
    {
        var lookup = new FakeLookup(new GeoLocation("美国", "加州", "洛杉矶"));
        var cache = new GeoLocationCache(lookup);

        var first = await cache.GetOrLookupAsync("8.8.8.8", CancellationToken.None);
        var second = await cache.GetOrLookupAsync("8.8.8.8", CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal(1, lookup.CallCount);
    }

    private sealed class FakeLookup : IGeoLookupService
    {
        private readonly GeoLocation? _location;

        public FakeLookup(GeoLocation? location)
        {
            _location = location;
        }

        public int CallCount { get; private set; }

        public Task<GeoLocation?> LookupAsync(string ipAddress, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_location);
        }
    }
}
