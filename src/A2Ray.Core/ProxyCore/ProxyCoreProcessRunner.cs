using System.Diagnostics;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.ProxyCore;

public sealed class ProxyCoreProcessRunner : IProxyCoreRunner
{
    private readonly string _coreExePath;
    private readonly string _configPath;
    private Process? _process;

    public ProxyCoreProcessRunner(string coreExePath, string configPath)
    {
        _coreExePath = coreExePath;
        _configPath = configPath;
    }

    public async Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
    {
        await StopAsync(cancellationToken);
        var config = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
        await File.WriteAllTextAsync(_configPath, config, cancellationToken);

        _process = Process.Start(new ProcessStartInfo
        {
            FileName = _coreExePath,
            Arguments = $"-config \"{_configPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_process is { HasExited: false })
        {
            _process.Kill(entireProcessTree: true);
            _process.Dispose();
        }

        _process = null;
        return Task.CompletedTask;
    }
}
