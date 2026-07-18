using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.ProxyCore;

public interface IProxyCoreRunner
{
    Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
