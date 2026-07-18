using System.Net;
using System.Net.Sockets;

namespace A2Ray.Core.Geo;

public interface IHostResolver
{
    Task<string?> ResolveAsync(string host, CancellationToken cancellationToken);
}

public sealed class DnsHostResolver : IHostResolver
{
    public async Task<string?> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        return addresses.FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork)?.ToString()
            ?? addresses.FirstOrDefault()?.ToString();
    }
}
