using System.ComponentModel;
using System.Diagnostics;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using Xunit;

namespace A2Ray.Core.Tests.ProxyCore;

public sealed class ProxyCoreProcessRunnerTests
{
    [Fact]
    public async Task StartAsync_WritesFilenameOnlyConfigBeforeLaunchingCore()
    {
        var configFileName = $"a2ray-{Guid.NewGuid():N}.json";
        var runner = new ProxyCoreProcessRunner("missing-proxy-core.exe", configFileName);
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

        try
        {
            await Assert.ThrowsAsync<Win32Exception>(() => runner.StartAsync(node, AppSettings.Defaults, CancellationToken.None));

            Assert.True(File.Exists(configFileName));
        }
        finally
        {
            File.Delete(configFileName);
        }
    }

    [Fact]
    public async Task StartAsync_RestartsLiveProcessAndStopCompletes()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var tempDirectory = Path.Combine(Path.GetTempPath(), $"a2ray-runner-{Guid.NewGuid():N}");
        var scriptPath = Path.Combine(tempDirectory, "fake-core.cmd");
        var markerPath = Path.Combine(tempDirectory, "started.txt");
        var configPath = Path.Combine(tempDirectory, "config.json");
        var processIds = new List<int>();
        ProxyCoreProcessRunner? runner = null;

        Directory.CreateDirectory(tempDirectory);
        await File.WriteAllTextAsync(
            scriptPath,
            """
            @echo off
            echo started>>"%~1"
            :loop
            ping.exe -n 2 127.0.0.1 >nul
            goto loop
            """);

        try
        {
            runner = new ProxyCoreProcessRunner("unused-fake-core.exe", configPath, _ =>
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
                    Arguments = $"/d /s /c \"\"{scriptPath}\" \"{markerPath}\"\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start fake proxy core.");
                processIds.Add(process.Id);
                return process;
            });
            var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

            await runner.StartAsync(node, AppSettings.Defaults, CancellationToken.None);
            await WaitForMarkerCountAsync(markerPath, expectedCount: 1);
            Assert.True(IsProcessRunning(processIds[0]));

            await runner.StartAsync(node, AppSettings.Defaults, CancellationToken.None);
            await WaitForMarkerCountAsync(markerPath, expectedCount: 2);
            Assert.Equal(2, processIds.Count);
            Assert.NotEqual(processIds[0], processIds[1]);
            await WaitForProcessExitAsync(processIds[0]);
            Assert.True(IsProcessRunning(processIds[1]));

            await runner.StopAsync(CancellationToken.None);
            await WaitForProcessExitAsync(processIds[1]);
        }
        finally
        {
            try
            {
                if (runner is not null)
                {
                    await runner.StopAsync(CancellationToken.None);
                }
            }
            finally
            {
                foreach (var processId in processIds)
                {
                    KillProcessTreeIfRunning(processId);
                }

                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task StopAsync_HonorsCancellationTokenWhileWaitingForExit()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var tempDirectory = Path.Combine(Path.GetTempPath(), $"a2ray-runner-{Guid.NewGuid():N}");
        var scriptPath = Path.Combine(tempDirectory, "fake-core.cmd");
        var markerPath = Path.Combine(tempDirectory, "started.txt");
        var configPath = Path.Combine(tempDirectory, "config.json");
        var processIds = new List<int>();
        ProxyCoreProcessRunner? runner = null;

        Directory.CreateDirectory(tempDirectory);
        await File.WriteAllTextAsync(
            scriptPath,
            """
            @echo off
            echo started>>"%~1"
            :loop
            ping.exe -n 2 127.0.0.1 >nul
            goto loop
            """);

        try
        {
            runner = new ProxyCoreProcessRunner("unused-fake-core.exe", configPath, _ =>
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
                    Arguments = $"/d /s /c \"\"{scriptPath}\" \"{markerPath}\"\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start fake proxy core.");
                processIds.Add(process.Id);
                return process;
            });
            var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

            await runner.StartAsync(node, AppSettings.Defaults, CancellationToken.None);
            await WaitForMarkerCountAsync(markerPath, expectedCount: 1);
            using var cancellationSource = new CancellationTokenSource();
            cancellationSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.StopAsync(cancellationSource.Token));
        }
        finally
        {
            try
            {
                if (runner is not null)
                {
                    await runner.StopAsync(CancellationToken.None);
                }
            }
            finally
            {
                foreach (var processId in processIds)
                {
                    KillProcessTreeIfRunning(processId);
                }

                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    private static async Task WaitForMarkerCountAsync(string markerPath, int expectedCount)
    {
        await WaitForConditionAsync(() =>
        {
            try
            {
                return File.Exists(markerPath) && File.ReadAllLines(markerPath).Length >= expectedCount;
            }
            catch (IOException)
            {
                return false;
            }
        }, $"fake proxy core to write marker {expectedCount}");
    }

    private static Task WaitForProcessExitAsync(int processId)
    {
        return WaitForConditionAsync(() => !IsProcessRunning(processId), $"process {processId} to exit");
    }

    private static async Task WaitForConditionAsync(Func<bool> condition, string description)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"Timed out waiting for {description}.");
    }

    private static bool IsProcessRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void KillProcessTreeIfRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();
            }
        }
        catch (ArgumentException)
        {
        }
    }
}
