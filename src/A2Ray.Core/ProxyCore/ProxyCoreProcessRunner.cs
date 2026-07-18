using System.Diagnostics;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.ProxyCore;

public sealed class ProxyCoreProcessRunner : IProxyCoreRunner
{
    private readonly string _coreExePath;
    private readonly string _configPath;
    private readonly Func<ProcessStartInfo, Process?> _startProcess;
    private Process? _process;

    public ProxyCoreProcessRunner(string coreExePath, string configPath)
        : this(coreExePath, configPath, Process.Start)
    {
    }

    internal ProxyCoreProcessRunner(
        string coreExePath,
        string configPath,
        Func<ProcessStartInfo, Process?> startProcess)
    {
        _coreExePath = coreExePath;
        _configPath = configPath;
        _startProcess = startProcess;
    }

    public async Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
    {
        await StopAsync(cancellationToken).ConfigureAwait(false);
        var config = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);
        var configDirectory = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrEmpty(configDirectory))
        {
            Directory.CreateDirectory(configDirectory);
        }

        await File.WriteAllTextAsync(_configPath, config, cancellationToken).ConfigureAwait(false);

        _process = _startProcess(new ProcessStartInfo
        {
            FileName = _coreExePath,
            Arguments = $"-config \"{_configPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var process = _process;
        if (process is null)
        {
            return;
        }

        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (process.HasExited)
            {
                _process = null;
                process.Dispose();
            }
        }
    }
}
