using A2Ray.Core.Health;
using Xunit;

namespace A2Ray.Core.Tests.Health;

public sealed class HealthCheckServiceTests
{
    [Fact]
    public async Task CheckAsync_ReturnsAvailableWhenAnyTargetSucceeds()
    {
        var service = new HealthCheckService(new FakeProbe([false, true]));
        var options = AppHealthOptions();

        var result = await service.CheckAsync(options, CancellationToken.None);

        Assert.True(result.Available);
    }

    [Fact]
    public async Task CheckAsync_ReturnsUnavailableWhenAllTargetsFail()
    {
        var service = new HealthCheckService(new FakeProbe([false, false]));
        var options = AppHealthOptions();

        var result = await service.CheckAsync(options, CancellationToken.None);

        Assert.False(result.Available);
    }

    private static HealthCheckOptions AppHealthOptions()
    {
        return new HealthCheckOptions(
            Enabled: true,
            Interval: TimeSpan.FromSeconds(30),
            Method: HealthCheckMethod.Http,
            Targets: [new Uri("https://www.google.com/generate_204"), new Uri("https://www.cloudflare.com/cdn-cgi/trace")],
            AutoSwitchEnabled: true,
            AutoUpdateSubscriptionsEnabled: true);
    }

    private sealed class FakeProbe : IHealthProbe
    {
        private readonly Queue<bool> _results;

        public FakeProbe(IEnumerable<bool> results)
        {
            _results = new Queue<bool>(results);
        }

        public Task<HealthCheckResult> CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken)
        {
            var success = _results.Dequeue();
            return Task.FromResult(new HealthCheckResult(success, target, success ? "OK" : "Failed"));
        }
    }
}
