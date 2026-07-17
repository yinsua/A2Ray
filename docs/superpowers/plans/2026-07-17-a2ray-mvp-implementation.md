# A2Ray MVP Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the first Windows-only A2Ray MVP that can manage subscriptions, parse nodes, persist settings, select allowed nodes, render proxy-core configs, apply Windows proxy/startup settings, and expose the workflow through a WPF desktop shell.

**Architecture:** Use a small .NET solution with a WPF app at the edge and a testable core library underneath it. The core owns subscriptions, node parsing, persistence, location policy, health checks, failover selection, routing config rendering, and proxy-core process control through interfaces. Windows registry, tray notifications, and WPF view models stay in the app project so the domain logic can be tested without touching Windows state.

**Tech Stack:** .NET 8, C# 12, WPF, xUnit, System.Text.Json, HttpClient, Windows registry APIs, xray-core-compatible JSON config as the first proxy-core target.

## Global Constraints

- Initial platform: Windows only.
- Compatibility target: common v2rayN subscription usage and common vmess, vless, trojan, and shadowsocks node links.
- Default system proxy mode: automatic system proxy configuration.
- Default route mode: bypass mainland China.
- Default network check interval: 30 seconds.
- Default health check method: HTTP.
- Default health check targets: Google plus Cloudflare or Microsoft Connect Test.
- Default startup subscription update: disabled.
- Default automatic node switching: enabled.
- Default automatic subscription recovery: enabled.
- Default location restriction: disabled.
- Location matching must use outlet IP geolocation, not node names.
- When location restriction is enabled, nodes with unknown geolocation are not allowed.
- Logs must not expose full subscription URLs, full node secrets, or sensitive credentials.
- Keep UI and Windows integration thin; core behavior must be covered by tests.
- Commit after each task with the exact commit message shown in the task.

---

## Scope Check

The PRD covers a full desktop client with several subsystems. This plan covers the first MVP implementation that satisfies the PRD acceptance criteria with focused, testable modules:

- desktop shell
- subscription import and parsing
- local persistence
- route mode modeling
- location allow-list filtering
- health checking
- automatic failover
- proxy-core config rendering and process control
- Windows system proxy and startup integration
- notifications and logs

Advanced visual polish, multi-core management UI, complex rule DSL editing, installer packaging, and bundled binary download automation are outside this plan.

## File Structure

Create this structure:

```text
A2Ray.sln
Directory.Build.props
src/
  A2Ray.Core/
    A2Ray.Core.csproj
    Diagnostics/
      AppLogEntry.cs
      LogSanitizer.cs
    Geo/
      GeoLocation.cs
      LocationPolicy.cs
    Health/
      HealthCheckOptions.cs
      HealthCheckResult.cs
      HealthCheckService.cs
      IHealthProbe.cs
    Nodes/
      ProxyNode.cs
      ProxyProtocol.cs
      NodeStatus.cs
      NodeUriParser.cs
    Persistence/
      AppSettings.cs
      AppState.cs
      JsonStateStore.cs
    Routing/
      BlacklistRule.cs
      RouteMode.cs
      RoutingOptions.cs
    Selection/
      FailoverCoordinator.cs
      NodeSelector.cs
    Subscriptions/
      Subscription.cs
      SubscriptionParser.cs
      SubscriptionService.cs
    ProxyCore/
      CoreConfigRenderer.cs
      IProxyCoreRunner.cs
      ProxyCoreProcessRunner.cs
  A2Ray.App/
    A2Ray.App.csproj
    App.xaml
    App.xaml.cs
    MainWindow.xaml
    MainWindow.xaml.cs
    ViewModels/
      MainViewModel.cs
      RelayCommand.cs
      NodeRowViewModel.cs
      SettingsViewModel.cs
    Windows/
      IRegistryGateway.cs
      RegistryGateway.cs
      StartupManager.cs
      SystemProxyManager.cs
      TrayNotifier.cs
tests/
  A2Ray.Core.Tests/
    A2Ray.Core.Tests.csproj
    Geo/
      LocationPolicyTests.cs
    Health/
      HealthCheckServiceTests.cs
    Nodes/
      NodeUriParserTests.cs
    Persistence/
      JsonStateStoreTests.cs
    ProxyCore/
      CoreConfigRendererTests.cs
    Routing/
      BlacklistRuleTests.cs
    Selection/
      FailoverCoordinatorTests.cs
    Subscriptions/
      SubscriptionParserTests.cs
README.md
```

Responsibilities:

- `A2Ray.Core`: pure application behavior and core orchestration, written so most logic is unit-testable.
- `A2Ray.App`: WPF UI, Windows registry integration, startup entry, tray notification, and app composition.
- `tests/A2Ray.Core.Tests`: fast unit tests for parsing, settings, matching, health, failover, and config rendering.

---

### Task 1: Scaffold Solution and Domain Types

**Files:**
- Create: `A2Ray.sln`
- Create: `Directory.Build.props`
- Create: `src/A2Ray.Core/A2Ray.Core.csproj`
- Create: `src/A2Ray.App/A2Ray.App.csproj`
- Create: `tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj`
- Create: `src/A2Ray.Core/Nodes/ProxyProtocol.cs`
- Create: `src/A2Ray.Core/Nodes/NodeStatus.cs`
- Create: `src/A2Ray.Core/Nodes/ProxyNode.cs`
- Create: `src/A2Ray.Core/Subscriptions/Subscription.cs`
- Create: `src/A2Ray.Core/Routing/RouteMode.cs`
- Create: `src/A2Ray.Core/Routing/RoutingOptions.cs`
- Create: `src/A2Ray.Core/Health/HealthCheckOptions.cs`
- Create: `src/A2Ray.Core/Geo/GeoLocation.cs`
- Create: `src/A2Ray.Core/Persistence/AppSettings.cs`
- Create: `src/A2Ray.Core/Persistence/AppState.cs`

**Interfaces:**
- Produces: `ProxyNode`, `Subscription`, `AppSettings`, `AppState`, and shared enums used by all later tasks.

- [ ] **Step 1: Create the .NET solution and projects**

Run:

```powershell
dotnet new sln -n A2Ray
dotnet new classlib -n A2Ray.Core -o src/A2Ray.Core
dotnet new wpf -n A2Ray.App -o src/A2Ray.App
dotnet new xunit -n A2Ray.Core.Tests -o tests/A2Ray.Core.Tests
dotnet sln A2Ray.sln add src/A2Ray.Core/A2Ray.Core.csproj
dotnet sln A2Ray.sln add src/A2Ray.App/A2Ray.App.csproj
dotnet sln A2Ray.sln add tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj
dotnet add src/A2Ray.App/A2Ray.App.csproj reference src/A2Ray.Core/A2Ray.Core.csproj
dotnet add tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj reference src/A2Ray.Core/A2Ray.Core.csproj
```

Expected: each command succeeds and `A2Ray.sln` contains three projects.

- [ ] **Step 2: Add shared build settings**

Create `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net8.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>12.0</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

- [ ] **Step 3: Replace `src/A2Ray.Core/A2Ray.Core.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0-windows</TargetFramework>
  </PropertyGroup>
</Project>
```

- [ ] **Step 4: Replace `src/A2Ray.App/A2Ray.App.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <UseWindowsForms>true</UseWindowsForms>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\A2Ray.Core\A2Ray.Core.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 5: Replace `tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0-windows</TargetFramework>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" Version="6.0.2" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.10.0" />
    <PackageReference Include="xunit" Version="2.8.1" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.1" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\A2Ray.Core\A2Ray.Core.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 6: Add domain model files**

Use these exact declarations:

```csharp
namespace A2Ray.Core.Nodes;

public enum ProxyProtocol
{
    Vmess,
    Vless,
    Trojan,
    Shadowsocks
}
```

```csharp
namespace A2Ray.Core.Nodes;

public enum NodeStatus
{
    Unknown,
    Available,
    Unavailable,
    GeoUnknown,
    LocationBlocked,
    Active
}
```

```csharp
using A2Ray.Core.Geo;

namespace A2Ray.Core.Nodes;

public sealed record ProxyNode(
    string Id,
    string Name,
    ProxyProtocol Protocol,
    string Host,
    int Port,
    string SubscriptionId,
    string RawLink,
    NodeStatus Status = NodeStatus.Unknown,
    GeoLocation? GeoLocation = null);
```

```csharp
namespace A2Ray.Core.Subscriptions;

public sealed record Subscription(
    string Id,
    string Name,
    Uri Url,
    DateTimeOffset? LastUpdatedAt,
    string StatusMessage,
    int NodeCount);
```

```csharp
namespace A2Ray.Core.Routing;

public enum RouteMode
{
    BypassMainland,
    Global,
    Blacklist
}
```

```csharp
namespace A2Ray.Core.Routing;

public sealed record RoutingOptions(RouteMode Mode, IReadOnlyList<string> UserBlacklistRules);
```

```csharp
namespace A2Ray.Core.Health;

public enum HealthCheckMethod
{
    Http,
    Tcp,
    Ping
}

public sealed record HealthCheckOptions(
    bool Enabled,
    TimeSpan Interval,
    HealthCheckMethod Method,
    IReadOnlyList<Uri> Targets,
    bool AutoSwitchEnabled,
    bool AutoUpdateSubscriptionsEnabled);
```

```csharp
namespace A2Ray.Core.Geo;

public sealed record GeoLocation(
    string Country,
    string? Region,
    string? City,
    string? Asn = null);
```

```csharp
using A2Ray.Core.Geo;
using A2Ray.Core.Health;
using A2Ray.Core.Routing;

namespace A2Ray.Core.Persistence;

public enum SystemProxyMode
{
    Clear,
    AutoConfigure,
    DoNotChange
}

public sealed record AppSettings(
    bool StartWithWindows,
    bool MinimizeToTrayOnStart,
    bool UpdateSubscriptionsOnStart,
    bool ContinueWithCachedNodesWhenStartupUpdateFails,
    SystemProxyMode SystemProxyMode,
    RoutingOptions Routing,
    HealthCheckOptions HealthCheck,
    bool LocationRestrictionEnabled,
    IReadOnlyList<GeoLocation> AllowedLocations,
    bool NotificationsEnabled)
{
    public static AppSettings Defaults { get; } = new(
        StartWithWindows: false,
        MinimizeToTrayOnStart: true,
        UpdateSubscriptionsOnStart: false,
        ContinueWithCachedNodesWhenStartupUpdateFails: true,
        SystemProxyMode: SystemProxyMode.AutoConfigure,
        Routing: new RoutingOptions(RouteMode.BypassMainland, Array.Empty<string>()),
        HealthCheck: new HealthCheckOptions(
            Enabled: true,
            Interval: TimeSpan.FromSeconds(30),
            Method: HealthCheckMethod.Http,
            Targets:
            [
                new Uri("https://www.google.com/generate_204"),
                new Uri("https://www.cloudflare.com/cdn-cgi/trace")
            ],
            AutoSwitchEnabled: true,
            AutoUpdateSubscriptionsEnabled: true),
        LocationRestrictionEnabled: false,
        AllowedLocations: Array.Empty<GeoLocation>(),
        NotificationsEnabled: true);
}
```

```csharp
using A2Ray.Core.Nodes;
using A2Ray.Core.Subscriptions;

namespace A2Ray.Core.Persistence;

public sealed record AppState(
    AppSettings Settings,
    IReadOnlyList<Subscription> Subscriptions,
    IReadOnlyList<ProxyNode> Nodes,
    string? ActiveNodeId)
{
    public static AppState Empty { get; } = new(
        AppSettings.Defaults,
        Array.Empty<Subscription>(),
        Array.Empty<ProxyNode>(),
        ActiveNodeId: null);
}
```

- [ ] **Step 7: Build**

Run:

```powershell
dotnet build A2Ray.sln
```

Expected: build succeeds.

- [ ] **Step 8: Commit**

```powershell
git add A2Ray.sln Directory.Build.props src tests
git commit -m "chore: scaffold A2Ray solution"
```

---

### Task 2: Parse Subscription Node Links

**Files:**
- Create: `src/A2Ray.Core/Nodes/NodeUriParser.cs`
- Create: `src/A2Ray.Core/Subscriptions/SubscriptionParser.cs`
- Create: `tests/A2Ray.Core.Tests/Nodes/NodeUriParserTests.cs`
- Create: `tests/A2Ray.Core.Tests/Subscriptions/SubscriptionParserTests.cs`

**Interfaces:**
- Consumes: `ProxyNode`, `ProxyProtocol`.
- Produces: `NodeUriParser.Parse(string rawLink, string subscriptionId): ProxyNode` and `SubscriptionParser.ParseNodes(string content, string subscriptionId): IReadOnlyList<ProxyNode>`.

- [ ] **Step 1: Write failing tests for URI parsing**

Create `tests/A2Ray.Core.Tests/Nodes/NodeUriParserTests.cs`:

```csharp
using A2Ray.Core.Nodes;

namespace A2Ray.Core.Tests.Nodes;

public sealed class NodeUriParserTests
{
    [Fact]
    public void ParseVlessUri_ReturnsNode()
    {
        var node = NodeUriParser.Parse(
            "vless://user-1@example.com:443?security=tls&type=tcp#US-California",
            "sub-1");

        Assert.Equal(ProxyProtocol.Vless, node.Protocol);
        Assert.Equal("example.com", node.Host);
        Assert.Equal(443, node.Port);
        Assert.Equal("US-California", node.Name);
        Assert.Equal("sub-1", node.SubscriptionId);
    }

    [Fact]
    public void ParseTrojanUri_ReturnsNode()
    {
        var node = NodeUriParser.Parse(
            "trojan://password@example.net:8443?security=tls#Japan-Tokyo",
            "sub-1");

        Assert.Equal(ProxyProtocol.Trojan, node.Protocol);
        Assert.Equal("example.net", node.Host);
        Assert.Equal(8443, node.Port);
        Assert.Equal("Japan-Tokyo", node.Name);
    }

    [Fact]
    public void ParseShadowsocksUri_ReturnsNode()
    {
        var node = NodeUriParser.Parse(
            "ss://YWVzLTI1Ni1nY206cGFzcw@example.org:8388#Singapore",
            "sub-1");

        Assert.Equal(ProxyProtocol.Shadowsocks, node.Protocol);
        Assert.Equal("example.org", node.Host);
        Assert.Equal(8388, node.Port);
        Assert.Equal("Singapore", node.Name);
    }
}
```

- [ ] **Step 2: Write failing tests for subscription content parsing**

Create `tests/A2Ray.Core.Tests/Subscriptions/SubscriptionParserTests.cs`:

```csharp
using System.Text;
using A2Ray.Core.Nodes;
using A2Ray.Core.Subscriptions;

namespace A2Ray.Core.Tests.Subscriptions;

public sealed class SubscriptionParserTests
{
    [Fact]
    public void ParseNodes_DecodesBase64SubscriptionAndSkipsInvalidLines()
    {
        var links = string.Join('\n',
            "vless://user@example.com:443#US",
            "not-a-node",
            "trojan://pass@example.net:443#JP");
        var content = Convert.ToBase64String(Encoding.UTF8.GetBytes(links));

        var nodes = SubscriptionParser.ParseNodes(content, "sub-1");

        Assert.Equal(2, nodes.Count);
        Assert.Contains(nodes, node => node.Protocol == ProxyProtocol.Vless);
        Assert.Contains(nodes, node => node.Protocol == ProxyProtocol.Trojan);
    }

    [Fact]
    public void ParseNodes_RemovesDuplicateRawLinks()
    {
        var link = "vless://user@example.com:443#US";
        var content = string.Join('\n', link, link);

        var nodes = SubscriptionParser.ParseNodes(content, "sub-1");

        Assert.Single(nodes);
    }
}
```

- [ ] **Step 3: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter "NodeUriParserTests|SubscriptionParserTests"
```

Expected: fail because `NodeUriParser` and `SubscriptionParser` do not exist.

- [ ] **Step 4: Implement node URI parsing**

Create `src/A2Ray.Core/Nodes/NodeUriParser.cs`:

```csharp
using System.Security.Cryptography;
using System.Text;

namespace A2Ray.Core.Nodes;

public static class NodeUriParser
{
    public static ProxyNode Parse(string rawLink, string subscriptionId)
    {
        if (string.IsNullOrWhiteSpace(rawLink))
        {
            throw new FormatException("Node link is empty.");
        }

        var uri = new Uri(rawLink.Trim());
        var protocol = uri.Scheme.ToLowerInvariant() switch
        {
            "vmess" => ProxyProtocol.Vmess,
            "vless" => ProxyProtocol.Vless,
            "trojan" => ProxyProtocol.Trojan,
            "ss" => ProxyProtocol.Shadowsocks,
            _ => throw new FormatException($"Unsupported node scheme: {uri.Scheme}.")
        };

        var name = string.IsNullOrWhiteSpace(uri.Fragment)
            ? $"{protocol}-{uri.Host}:{uri.Port}"
            : Uri.UnescapeDataString(uri.Fragment.TrimStart('#'));

        return new ProxyNode(
            Id: StableId(rawLink),
            Name: name,
            Protocol: protocol,
            Host: uri.Host,
            Port: uri.Port,
            SubscriptionId: subscriptionId,
            RawLink: rawLink.Trim());
    }

    private static string StableId(string rawLink)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawLink.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
```

- [ ] **Step 5: Implement subscription parsing**

Create `src/A2Ray.Core/Subscriptions/SubscriptionParser.cs`:

```csharp
using System.Text;
using A2Ray.Core.Nodes;

namespace A2Ray.Core.Subscriptions;

public static class SubscriptionParser
{
    public static IReadOnlyList<ProxyNode> ParseNodes(string content, string subscriptionId)
    {
        var text = TryDecodeBase64(content) ?? content;
        var nodes = new List<ProxyNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var raw = line.Trim();
            if (!seen.Add(raw))
            {
                continue;
            }

            try
            {
                nodes.Add(NodeUriParser.Parse(raw, subscriptionId));
            }
            catch (FormatException)
            {
                continue;
            }
            catch (UriFormatException)
            {
                continue;
            }
        }

        return nodes;
    }

    private static string? TryDecodeBase64(string content)
    {
        try
        {
            var normalized = content.Trim();
            var padding = normalized.Length % 4;
            if (padding > 0)
            {
                normalized = normalized.PadRight(normalized.Length + 4 - padding, '=');
            }

            var bytes = Convert.FromBase64String(normalized);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
```

- [ ] **Step 6: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter "NodeUriParserTests|SubscriptionParserTests"
```

Expected: pass.

- [ ] **Step 7: Commit**

```powershell
git add src/A2Ray.Core/Nodes/NodeUriParser.cs src/A2Ray.Core/Subscriptions/SubscriptionParser.cs tests/A2Ray.Core.Tests/Nodes/NodeUriParserTests.cs tests/A2Ray.Core.Tests/Subscriptions/SubscriptionParserTests.cs
git commit -m "feat: parse subscription node links"
```

---

### Task 3: Persist Settings, Subscriptions, and Nodes

**Files:**
- Create: `src/A2Ray.Core/Persistence/JsonStateStore.cs`
- Create: `tests/A2Ray.Core.Tests/Persistence/JsonStateStoreTests.cs`

**Interfaces:**
- Consumes: `AppState`.
- Produces: `JsonStateStore.LoadAsync(CancellationToken): Task<AppState>` and `JsonStateStore.SaveAsync(AppState, CancellationToken): Task`.

- [ ] **Step 1: Write failing persistence tests**

Create `tests/A2Ray.Core.Tests/Persistence/JsonStateStoreTests.cs`:

```csharp
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.Tests.Persistence;

public sealed class JsonStateStoreTests
{
    [Fact]
    public async Task LoadAsync_ReturnsEmptyStateWhenFileDoesNotExist()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "state.json");
        var store = new JsonStateStore(path);

        var state = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(AppSettings.Defaults, state.Settings);
        Assert.Empty(state.Nodes);
    }

    [Fact]
    public async Task SaveAsyncThenLoadAsync_RoundTripsState()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "state.json");
        var store = new JsonStateStore(path);
        var state = AppState.Empty with
        {
            Nodes =
            [
                new ProxyNode("id-1", "US", ProxyProtocol.Vless, "example.com", 443, "sub-1", "vless://user@example.com:443#US")
            ],
            ActiveNodeId = "id-1"
        };

        await store.SaveAsync(state, CancellationToken.None);
        var loaded = await store.LoadAsync(CancellationToken.None);

        Assert.Equal("id-1", loaded.ActiveNodeId);
        Assert.Single(loaded.Nodes);
        Assert.Equal("example.com", loaded.Nodes[0].Host);
    }
}
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter JsonStateStoreTests
```

Expected: fail because `JsonStateStore` does not exist.

- [ ] **Step 3: Implement JSON persistence**

Create `src/A2Ray.Core/Persistence/JsonStateStore.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace A2Ray.Core.Persistence;

public sealed class JsonStateStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _path;

    public JsonStateStore(string path)
    {
        _path = path;
    }

    public async Task<AppState> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return AppState.Empty;
        }

        await using var stream = File.OpenRead(_path);
        var state = await JsonSerializer.DeserializeAsync<AppState>(stream, Options, cancellationToken);
        return state ?? AppState.Empty;
    }

    public async Task SaveAsync(AppState state, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, state, Options, cancellationToken);
    }
}
```

- [ ] **Step 4: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter JsonStateStoreTests
```

Expected: pass.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.Core/Persistence/JsonStateStore.cs tests/A2Ray.Core.Tests/Persistence/JsonStateStoreTests.cs
git commit -m "feat: persist local app state"
```

---

### Task 4: Implement Location Allow-List Matching

**Files:**
- Create: `src/A2Ray.Core/Geo/LocationPolicy.cs`
- Create: `tests/A2Ray.Core.Tests/Geo/LocationPolicyTests.cs`

**Interfaces:**
- Consumes: `GeoLocation`.
- Produces: `LocationPolicy.IsAllowed(GeoLocation? nodeLocation, bool restrictionEnabled, IReadOnlyList<GeoLocation> allowedLocations): bool`.

- [ ] **Step 1: Write failing location policy tests**

Create `tests/A2Ray.Core.Tests/Geo/LocationPolicyTests.cs`:

```csharp
using A2Ray.Core.Geo;

namespace A2Ray.Core.Tests.Geo;

public sealed class LocationPolicyTests
{
    [Fact]
    public void IsAllowed_ReturnsTrueWhenRestrictionDisabled()
    {
        var allowed = LocationPolicy.IsAllowed(null, restrictionEnabled: false, Array.Empty<GeoLocation>());

        Assert.True(allowed);
    }

    [Fact]
    public void IsAllowed_ReturnsFalseForUnknownLocationWhenRestrictionEnabled()
    {
        var allowed = LocationPolicy.IsAllowed(null, restrictionEnabled: true, [new GeoLocation("美国", null, null)]);

        Assert.False(allowed);
    }

    [Fact]
    public void IsAllowed_MatchesCountryLevelRule()
    {
        var allowed = LocationPolicy.IsAllowed(
            new GeoLocation("美国", "加州", "洛杉矶"),
            restrictionEnabled: true,
            [new GeoLocation("美国", null, null)]);

        Assert.True(allowed);
    }

    [Fact]
    public void IsAllowed_MatchesRegionLevelRule()
    {
        var allowed = LocationPolicy.IsAllowed(
            new GeoLocation("美国", "加州", "洛杉矶"),
            restrictionEnabled: true,
            [new GeoLocation("美国", "加州", null)]);

        Assert.True(allowed);
    }

    [Fact]
    public void IsAllowed_RejectsDifferentRegion()
    {
        var allowed = LocationPolicy.IsAllowed(
            new GeoLocation("美国", "纽约州", "纽约"),
            restrictionEnabled: true,
            [new GeoLocation("美国", "加州", null)]);

        Assert.False(allowed);
    }
}
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter LocationPolicyTests
```

Expected: fail because `LocationPolicy` does not exist.

- [ ] **Step 3: Implement `LocationPolicy`**

Create `src/A2Ray.Core/Geo/LocationPolicy.cs`:

```csharp
namespace A2Ray.Core.Geo;

public static class LocationPolicy
{
    public static bool IsAllowed(
        GeoLocation? nodeLocation,
        bool restrictionEnabled,
        IReadOnlyList<GeoLocation> allowedLocations)
    {
        if (!restrictionEnabled)
        {
            return true;
        }

        if (nodeLocation is null || allowedLocations.Count == 0)
        {
            return false;
        }

        return allowedLocations.Any(rule => Matches(nodeLocation, rule));
    }

    private static bool Matches(GeoLocation node, GeoLocation rule)
    {
        return Equal(node.Country, rule.Country)
            && EmptyOrEqual(rule.Region, node.Region)
            && EmptyOrEqual(rule.City, node.City);
    }

    private static bool EmptyOrEqual(string? expected, string? actual)
    {
        return string.IsNullOrWhiteSpace(expected) || Equal(actual, expected);
    }

    private static bool Equal(string? left, string? right)
    {
        return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
```

- [ ] **Step 4: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter LocationPolicyTests
```

Expected: pass.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.Core/Geo/LocationPolicy.cs tests/A2Ray.Core.Tests/Geo/LocationPolicyTests.cs
git commit -m "feat: add location allow list policy"
```

---

### Task 5: Add Blacklist Rule Matching and Routing Options

**Files:**
- Create: `src/A2Ray.Core/Routing/BlacklistRule.cs`
- Create: `tests/A2Ray.Core.Tests/Routing/BlacklistRuleTests.cs`

**Interfaces:**
- Consumes: raw blacklist rule strings.
- Produces: `BlacklistRule.Parse(string raw): BlacklistRule` and `BlacklistRule.IsMatch(string hostOrIp): bool`.

- [ ] **Step 1: Write failing blacklist tests**

Create `tests/A2Ray.Core.Tests/Routing/BlacklistRuleTests.cs`:

```csharp
using A2Ray.Core.Routing;

namespace A2Ray.Core.Tests.Routing;

public sealed class BlacklistRuleTests
{
    [Fact]
    public void IsMatch_MatchesExactDomain()
    {
        var rule = BlacklistRule.Parse("example.com");

        Assert.True(rule.IsMatch("example.com"));
        Assert.False(rule.IsMatch("api.example.com"));
    }

    [Fact]
    public void IsMatch_MatchesWildcardDomain()
    {
        var rule = BlacklistRule.Parse("*.example.com");

        Assert.True(rule.IsMatch("api.example.com"));
        Assert.False(rule.IsMatch("example.net"));
    }

    [Fact]
    public void IsMatch_MatchesExactIp()
    {
        var rule = BlacklistRule.Parse("1.2.3.4");

        Assert.True(rule.IsMatch("1.2.3.4"));
        Assert.False(rule.IsMatch("1.2.3.5"));
    }

    [Fact]
    public void IsMatch_MatchesCidr()
    {
        var rule = BlacklistRule.Parse("1.2.3.0/24");

        Assert.True(rule.IsMatch("1.2.3.4"));
        Assert.False(rule.IsMatch("1.2.4.4"));
    }
}
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter BlacklistRuleTests
```

Expected: fail because `BlacklistRule` does not exist.

- [ ] **Step 3: Implement blacklist rule matching**

Create `src/A2Ray.Core/Routing/BlacklistRule.cs`:

```csharp
using System.Net;

namespace A2Ray.Core.Routing;

public sealed class BlacklistRule
{
    private readonly string _raw;
    private readonly string _kind;
    private readonly IPAddress? _network;
    private readonly int _prefixLength;

    private BlacklistRule(string raw, string kind, IPAddress? network = null, int prefixLength = 0)
    {
        _raw = raw;
        _kind = kind;
        _network = network;
        _prefixLength = prefixLength;
    }

    public static BlacklistRule Parse(string raw)
    {
        var value = raw.Trim();
        if (value.Contains('/', StringComparison.Ordinal))
        {
            var parts = value.Split('/');
            return new BlacklistRule(value, "cidr", IPAddress.Parse(parts[0]), int.Parse(parts[1]));
        }

        if (IPAddress.TryParse(value, out var ip))
        {
            return new BlacklistRule(value, "ip", ip);
        }

        if (value.StartsWith("*.", StringComparison.Ordinal))
        {
            return new BlacklistRule(value[2..], "wildcard-domain");
        }

        return new BlacklistRule(value, "domain");
    }

    public bool IsMatch(string hostOrIp)
    {
        var value = hostOrIp.Trim();
        return _kind switch
        {
            "domain" => string.Equals(value, _raw, StringComparison.OrdinalIgnoreCase),
            "wildcard-domain" => value.EndsWith("." + _raw, StringComparison.OrdinalIgnoreCase),
            "ip" => IPAddress.TryParse(value, out var ip) && ip.Equals(_network),
            "cidr" => IPAddress.TryParse(value, out var ip) && IsInCidr(ip),
            _ => false
        };
    }

    private bool IsInCidr(IPAddress address)
    {
        var addressBytes = address.GetAddressBytes();
        var networkBytes = _network!.GetAddressBytes();
        if (addressBytes.Length != networkBytes.Length)
        {
            return false;
        }

        var fullBytes = _prefixLength / 8;
        var remainingBits = _prefixLength % 8;

        for (var i = 0; i < fullBytes; i++)
        {
            if (addressBytes[i] != networkBytes[i])
            {
                return false;
            }
        }

        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (addressBytes[fullBytes] & mask) == (networkBytes[fullBytes] & mask);
    }
}
```

- [ ] **Step 4: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter BlacklistRuleTests
```

Expected: pass.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.Core/Routing/BlacklistRule.cs tests/A2Ray.Core.Tests/Routing/BlacklistRuleTests.cs
git commit -m "feat: match blacklist routing rules"
```

---

### Task 6: Implement Subscription Fetching Service

**Files:**
- Create: `src/A2Ray.Core/Subscriptions/SubscriptionService.cs`
- Create: `tests/A2Ray.Core.Tests/Subscriptions/SubscriptionServiceTests.cs`

**Interfaces:**
- Consumes: `SubscriptionParser.ParseNodes`.
- Produces: `SubscriptionService.UpdateAsync(Subscription subscription, CancellationToken cancellationToken): Task<SubscriptionUpdateResult>`.

- [ ] **Step 1: Add service test with fake HTTP handler**

Create `tests/A2Ray.Core.Tests/Subscriptions/SubscriptionServiceTests.cs`:

```csharp
using System.Net;
using A2Ray.Core.Subscriptions;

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
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter SubscriptionServiceTests
```

Expected: fail because `SubscriptionService` and `SubscriptionUpdateResult` do not exist.

- [ ] **Step 3: Implement `SubscriptionService`**

Create `src/A2Ray.Core/Subscriptions/SubscriptionService.cs`:

```csharp
using A2Ray.Core.Nodes;

namespace A2Ray.Core.Subscriptions;

public sealed record SubscriptionUpdateResult(
    bool Success,
    Subscription Subscription,
    IReadOnlyList<ProxyNode> Nodes);

public sealed class SubscriptionService
{
    private readonly HttpClient _httpClient;

    public SubscriptionService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<SubscriptionUpdateResult> UpdateAsync(
        Subscription subscription,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.GetAsync(subscription.Url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new SubscriptionUpdateResult(
                    false,
                    subscription with
                    {
                        StatusMessage = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                        LastUpdatedAt = DateTimeOffset.UtcNow
                    },
                    Array.Empty<ProxyNode>());
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var nodes = SubscriptionParser.ParseNodes(content, subscription.Id);
            return new SubscriptionUpdateResult(
                true,
                subscription with
                {
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                    StatusMessage = "Updated",
                    NodeCount = nodes.Count
                },
                nodes);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new SubscriptionUpdateResult(
                false,
                subscription with
                {
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                    StatusMessage = ex.Message
                },
                Array.Empty<ProxyNode>());
        }
    }
}
```

- [ ] **Step 4: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter SubscriptionServiceTests
```

Expected: pass.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.Core/Subscriptions/SubscriptionService.cs tests/A2Ray.Core.Tests/Subscriptions/SubscriptionServiceTests.cs
git commit -m "feat: fetch and parse subscriptions"
```

---

### Task 7: Implement Health Checking

**Files:**
- Create: `src/A2Ray.Core/Health/IHealthProbe.cs`
- Create: `src/A2Ray.Core/Health/HealthCheckResult.cs`
- Create: `src/A2Ray.Core/Health/HealthCheckService.cs`
- Create: `tests/A2Ray.Core.Tests/Health/HealthCheckServiceTests.cs`

**Interfaces:**
- Produces: `IHealthProbe.CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken): Task<HealthCheckResult>` and `HealthCheckService.CheckAsync(HealthCheckOptions options, CancellationToken cancellationToken): Task<HealthCheckResult>`.

- [ ] **Step 1: Write failing health check tests**

Create `tests/A2Ray.Core.Tests/Health/HealthCheckServiceTests.cs`:

```csharp
using A2Ray.Core.Health;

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
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter HealthCheckServiceTests
```

Expected: fail because health check types do not exist.

- [ ] **Step 3: Implement health check abstractions**

Create `src/A2Ray.Core/Health/HealthCheckResult.cs`:

```csharp
namespace A2Ray.Core.Health;

public sealed record HealthCheckResult(bool Available, Uri? Target, string Message);
```

Create `src/A2Ray.Core/Health/IHealthProbe.cs`:

```csharp
namespace A2Ray.Core.Health;

public interface IHealthProbe
{
    Task<HealthCheckResult> CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken);
}
```

Create `src/A2Ray.Core/Health/HealthCheckService.cs`:

```csharp
namespace A2Ray.Core.Health;

public sealed class HealthCheckService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
    private readonly IHealthProbe _probe;

    public HealthCheckService(IHealthProbe probe)
    {
        _probe = probe;
    }

    public async Task<HealthCheckResult> CheckAsync(
        HealthCheckOptions options,
        CancellationToken cancellationToken)
    {
        if (!options.Enabled)
        {
            return new HealthCheckResult(true, null, "Health check disabled.");
        }

        foreach (var target in options.Targets)
        {
            var result = await _probe.CheckAsync(target, DefaultTimeout, cancellationToken);
            if (result.Available)
            {
                return result;
            }
        }

        return new HealthCheckResult(false, null, "All health check targets failed.");
    }
}
```

- [ ] **Step 4: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter HealthCheckServiceTests
```

Expected: pass.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.Core/Health/IHealthProbe.cs src/A2Ray.Core/Health/HealthCheckResult.cs src/A2Ray.Core/Health/HealthCheckService.cs tests/A2Ray.Core.Tests/Health/HealthCheckServiceTests.cs
git commit -m "feat: add health check service"
```

---

### Task 8: Implement Node Selection and Failover

**Files:**
- Create: `src/A2Ray.Core/Selection/NodeSelector.cs`
- Create: `src/A2Ray.Core/Selection/FailoverCoordinator.cs`
- Create: `tests/A2Ray.Core.Tests/Selection/FailoverCoordinatorTests.cs`

**Interfaces:**
- Consumes: `ProxyNode`, `AppSettings`, `LocationPolicy`, `HealthCheckService`.
- Produces: `NodeSelector.NextCandidate(...)` and `FailoverCoordinator.RecoverAsync(...)`.

- [ ] **Step 1: Write failing failover tests**

Create `tests/A2Ray.Core.Tests/Selection/FailoverCoordinatorTests.cs`:

```csharp
using A2Ray.Core.Geo;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.Selection;

namespace A2Ray.Core.Tests.Selection;

public sealed class FailoverCoordinatorTests
{
    [Fact]
    public void NextCandidate_SkipsUnavailableAndLocationBlockedNodes()
    {
        var nodes = new[]
        {
            new ProxyNode("1", "Bad", ProxyProtocol.Vless, "bad.example", 443, "sub", "vless://bad", NodeStatus.Unavailable, new GeoLocation("美国", "纽约州", "纽约")),
            new ProxyNode("2", "Blocked", ProxyProtocol.Vless, "blocked.example", 443, "sub", "vless://blocked", NodeStatus.Unknown, new GeoLocation("日本", "东京", "东京")),
            new ProxyNode("3", "Allowed", ProxyProtocol.Vless, "ok.example", 443, "sub", "vless://ok", NodeStatus.Unknown, new GeoLocation("美国", "加州", "洛杉矶"))
        };
        var settings = AppSettings.Defaults with
        {
            LocationRestrictionEnabled = true,
            AllowedLocations = [new GeoLocation("美国", "加州", null)]
        };

        var next = NodeSelector.NextCandidate(nodes, currentNodeId: "1", settings);

        Assert.NotNull(next);
        Assert.Equal("3", next.Id);
    }

    [Fact]
    public void NextCandidate_ReturnsNullWhenNoNodeMatches()
    {
        var nodes = new[]
        {
            new ProxyNode("1", "UnknownGeo", ProxyProtocol.Vless, "a.example", 443, "sub", "vless://a", NodeStatus.Unknown, null)
        };
        var settings = AppSettings.Defaults with
        {
            LocationRestrictionEnabled = true,
            AllowedLocations = [new GeoLocation("美国", null, null)]
        };

        var next = NodeSelector.NextCandidate(nodes, currentNodeId: "1", settings);

        Assert.Null(next);
    }
}
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter FailoverCoordinatorTests
```

Expected: fail because `NodeSelector` does not exist.

- [ ] **Step 3: Implement `NodeSelector`**

Create `src/A2Ray.Core/Selection/NodeSelector.cs`:

```csharp
using A2Ray.Core.Geo;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.Selection;

public static class NodeSelector
{
    public static ProxyNode? NextCandidate(
        IReadOnlyList<ProxyNode> nodes,
        string? currentNodeId,
        AppSettings settings)
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        var start = string.IsNullOrWhiteSpace(currentNodeId)
            ? -1
            : Array.FindIndex(nodes.ToArray(), node => node.Id == currentNodeId);

        for (var offset = 1; offset <= nodes.Count; offset++)
        {
            var index = (start + offset + nodes.Count) % nodes.Count;
            var node = nodes[index];
            if (node.Status == NodeStatus.Unavailable)
            {
                continue;
            }

            if (!LocationPolicy.IsAllowed(
                    node.GeoLocation,
                    settings.LocationRestrictionEnabled,
                    settings.AllowedLocations))
            {
                continue;
            }

            return node;
        }

        return null;
    }
}
```

- [ ] **Step 4: Add `FailoverCoordinator` shell for later orchestration**

Create `src/A2Ray.Core/Selection/FailoverCoordinator.cs`:

```csharp
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.Selection;

public sealed record FailoverDecision(
    ProxyNode? Candidate,
    bool ShouldUpdateSubscriptions,
    string Message);

public sealed class FailoverCoordinator
{
    public FailoverDecision DecideNext(
        IReadOnlyList<ProxyNode> nodes,
        string? currentNodeId,
        AppSettings settings)
    {
        var candidate = NodeSelector.NextCandidate(nodes, currentNodeId, settings);
        return candidate is null
            ? new FailoverDecision(null, settings.HealthCheck.AutoUpdateSubscriptionsEnabled, "No local candidate is available.")
            : new FailoverDecision(candidate, false, $"Switch to {candidate.Name}.");
    }
}
```

- [ ] **Step 5: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter FailoverCoordinatorTests
```

Expected: pass.

- [ ] **Step 6: Commit**

```powershell
git add src/A2Ray.Core/Selection/NodeSelector.cs src/A2Ray.Core/Selection/FailoverCoordinator.cs tests/A2Ray.Core.Tests/Selection/FailoverCoordinatorTests.cs
git commit -m "feat: select failover node candidates"
```

---

### Task 9: Render Proxy-Core Configuration

**Files:**
- Create: `src/A2Ray.Core/ProxyCore/CoreConfigRenderer.cs`
- Create: `src/A2Ray.Core/ProxyCore/IProxyCoreRunner.cs`
- Create: `src/A2Ray.Core/ProxyCore/ProxyCoreProcessRunner.cs`
- Create: `tests/A2Ray.Core.Tests/ProxyCore/CoreConfigRendererTests.cs`

**Interfaces:**
- Consumes: `ProxyNode`, `AppSettings`, `RoutingOptions`.
- Produces: `CoreConfigRenderer.Render(ProxyNode node, AppSettings settings, int socksPort, int httpPort): string` and `IProxyCoreRunner`.

- [ ] **Step 1: Write failing config renderer tests**

Create `tests/A2Ray.Core.Tests/ProxyCore/CoreConfigRendererTests.cs`:

```csharp
using System.Text.Json;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Routing;

namespace A2Ray.Core.Tests.ProxyCore;

public sealed class CoreConfigRendererTests
{
    [Fact]
    public void Render_IncludesInboundPortsAndSelectedNode()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");

        var json = CoreConfigRenderer.Render(node, AppSettings.Defaults, socksPort: 10808, httpPort: 10809);
        using var document = JsonDocument.Parse(json);

        Assert.Contains("10808", json, StringComparison.Ordinal);
        Assert.Contains("10809", json, StringComparison.Ordinal);
        Assert.Contains("example.com", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_UsesGlobalRoutingWhenConfigured()
    {
        var node = new ProxyNode("1", "US", ProxyProtocol.Vless, "example.com", 443, "sub", "vless://user@example.com:443#US");
        var settings = AppSettings.Defaults with
        {
            Routing = new RoutingOptions(RouteMode.Global, Array.Empty<string>())
        };

        var json = CoreConfigRenderer.Render(node, settings, socksPort: 10808, httpPort: 10809);

        Assert.Contains("\"domainStrategy\"", json, StringComparison.Ordinal);
        Assert.Contains("\"proxy\"", json, StringComparison.Ordinal);
    }
}
```

- [ ] **Step 2: Run tests and verify they fail**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter CoreConfigRendererTests
```

Expected: fail because proxy-core files do not exist.

- [ ] **Step 3: Implement config renderer**

Create `src/A2Ray.Core/ProxyCore/CoreConfigRenderer.cs`:

```csharp
using System.Text.Json;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;

namespace A2Ray.Core.ProxyCore;

public static class CoreConfigRenderer
{
    public static string Render(ProxyNode node, AppSettings settings, int socksPort, int httpPort)
    {
        var outbound = new Dictionary<string, object?>
        {
            ["tag"] = "proxy",
            ["protocol"] = node.Protocol switch
            {
                ProxyProtocol.Shadowsocks => "shadowsocks",
                ProxyProtocol.Trojan => "trojan",
                ProxyProtocol.Vless => "vless",
                ProxyProtocol.Vmess => "vmess",
                _ => throw new InvalidOperationException("Unsupported proxy protocol.")
            },
            ["settings"] = new
            {
                vnext = new[]
                {
                    new
                    {
                        address = node.Host,
                        port = node.Port,
                        users = Array.Empty<object>()
                    }
                }
            }
        };

        var config = new
        {
            log = new { loglevel = "warning" },
            inbounds = new object[]
            {
                new { tag = "socks", port = socksPort, listen = "127.0.0.1", protocol = "socks" },
                new { tag = "http", port = httpPort, listen = "127.0.0.1", protocol = "http" }
            },
            outbounds = new object[]
            {
                outbound,
                new { tag = "direct", protocol = "freedom" },
                new { tag = "block", protocol = "blackhole" }
            },
            routing = RenderRouting(settings.Routing)
        };

        return JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
    }

    private static object RenderRouting(RoutingOptions routing)
    {
        return routing.Mode switch
        {
            RouteMode.Global => new
            {
                domainStrategy = "AsIs",
                rules = new object[]
                {
                    new { type = "field", outboundTag = "proxy", network = "tcp,udp" }
                }
            },
            RouteMode.Blacklist => new
            {
                domainStrategy = "AsIs",
                rules = routing.UserBlacklistRules.Select(rule => new
                {
                    type = "field",
                    outboundTag = "proxy",
                    domain = new[] { rule }
                }).ToArray()
            },
            _ => new
            {
                domainStrategy = "IPIfNonMatch",
                rules = new object[]
                {
                    new { type = "field", outboundTag = "direct", domain = new[] { "geosite:cn" } },
                    new { type = "field", outboundTag = "direct", ip = new[] { "geoip:cn", "geoip:private" } }
                }
            }
        };
    }
}
```

- [ ] **Step 4: Implement proxy-core runner interface and process runner**

Create `src/A2Ray.Core/ProxyCore/IProxyCoreRunner.cs`:

```csharp
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.ProxyCore;

public interface IProxyCoreRunner
{
    Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
```

Create `src/A2Ray.Core/ProxyCore/ProxyCoreProcessRunner.cs`:

```csharp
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
```

- [ ] **Step 5: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter CoreConfigRendererTests
```

Expected: pass.

- [ ] **Step 6: Commit**

```powershell
git add src/A2Ray.Core/ProxyCore tests/A2Ray.Core.Tests/ProxyCore/CoreConfigRendererTests.cs
git commit -m "feat: render proxy core configuration"
```

---

### Task 10: Add Windows Proxy, Startup, and Tray Integration

**Files:**
- Create: `src/A2Ray.App/Windows/IRegistryGateway.cs`
- Create: `src/A2Ray.App/Windows/RegistryGateway.cs`
- Create: `src/A2Ray.App/Windows/SystemProxyManager.cs`
- Create: `src/A2Ray.App/Windows/StartupManager.cs`
- Create: `src/A2Ray.App/Windows/TrayNotifier.cs`

**Interfaces:**
- Consumes: `SystemProxyMode`.
- Produces: `SystemProxyManager.Apply(SystemProxyMode mode, int httpPort)`, `StartupManager.SetEnabled(bool enabled)`, and `TrayNotifier.Notify(string title, string message)`.

- [ ] **Step 1: Add Windows integration abstractions**

Create `src/A2Ray.App/Windows/IRegistryGateway.cs`:

```csharp
namespace A2Ray.App.Windows;

public interface IRegistryGateway
{
    void SetCurrentUserValue(string subKey, string name, object value);

    void DeleteCurrentUserValue(string subKey, string name);
}
```

Create `src/A2Ray.App/Windows/RegistryGateway.cs`:

```csharp
using Microsoft.Win32;

namespace A2Ray.App.Windows;

public sealed class RegistryGateway : IRegistryGateway
{
    public void SetCurrentUserValue(string subKey, string name, object value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(subKey);
        key.SetValue(name, value);
    }

    public void DeleteCurrentUserValue(string subKey, string name)
    {
        using var key = Registry.CurrentUser.CreateSubKey(subKey);
        key.DeleteValue(name, throwOnMissingValue: false);
    }
}
```

- [ ] **Step 2: Implement system proxy manager**

Create `src/A2Ray.App/Windows/SystemProxyManager.cs`:

```csharp
using A2Ray.Core.Persistence;

namespace A2Ray.App.Windows;

public sealed class SystemProxyManager
{
    private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private readonly IRegistryGateway _registry;

    public SystemProxyManager(IRegistryGateway registry)
    {
        _registry = registry;
    }

    public void Apply(SystemProxyMode mode, int httpPort)
    {
        switch (mode)
        {
            case SystemProxyMode.Clear:
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyEnable", 0);
                _registry.DeleteCurrentUserValue(InternetSettingsKey, "ProxyServer");
                break;
            case SystemProxyMode.AutoConfigure:
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyEnable", 1);
                _registry.SetCurrentUserValue(InternetSettingsKey, "ProxyServer", $"127.0.0.1:{httpPort}");
                break;
            case SystemProxyMode.DoNotChange:
                break;
            default:
                throw new InvalidOperationException($"Unsupported system proxy mode: {mode}.");
        }
    }
}
```

- [ ] **Step 3: Implement startup manager**

Create `src/A2Ray.App/Windows/StartupManager.cs`:

```csharp
namespace A2Ray.App.Windows;

public sealed class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly IRegistryGateway _registry;

    public StartupManager(IRegistryGateway registry)
    {
        _registry = registry;
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            _registry.SetCurrentUserValue(RunKey, "A2Ray", Environment.ProcessPath ?? "A2Ray.exe");
            return;
        }

        _registry.DeleteCurrentUserValue(RunKey, "A2Ray");
    }
}
```

- [ ] **Step 4: Implement tray notifier**

Create `src/A2Ray.App/Windows/TrayNotifier.cs`:

```csharp
using System.Windows.Forms;

namespace A2Ray.App.Windows;

public sealed class TrayNotifier : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public TrayNotifier()
    {
        _notifyIcon = new NotifyIcon
        {
            Text = "A2Ray",
            Visible = true,
            Icon = System.Drawing.SystemIcons.Application
        };
    }

    public void Notify(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(3000);
    }

    public void Dispose()
    {
        _notifyIcon.Dispose();
    }
}
```

- [ ] **Step 5: Build app**

Run:

```powershell
dotnet build src/A2Ray.App/A2Ray.App.csproj
```

Expected: build succeeds.

- [ ] **Step 6: Commit**

```powershell
git add src/A2Ray.App/Windows
git commit -m "feat: add Windows integration services"
```

---

### Task 11: Build WPF Shell and View Models

**Files:**
- Create: `src/A2Ray.App/ViewModels/RelayCommand.cs`
- Create: `src/A2Ray.App/ViewModels/NodeRowViewModel.cs`
- Create: `src/A2Ray.App/ViewModels/SettingsViewModel.cs`
- Create: `src/A2Ray.App/ViewModels/MainViewModel.cs`
- Modify: `src/A2Ray.App/App.xaml`
- Modify: `src/A2Ray.App/App.xaml.cs`
- Modify: `src/A2Ray.App/MainWindow.xaml`
- Modify: `src/A2Ray.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `AppState`, `JsonStateStore`, `SubscriptionService`, `IProxyCoreRunner`, `SystemProxyManager`, `StartupManager`, `TrayNotifier`.
- Produces: usable WPF screen with subscription input, node table, proxy mode selector, route mode selector, location restriction fields, health interval field, and command buttons.

- [ ] **Step 1: Add command helper**

Create `src/A2Ray.App/ViewModels/RelayCommand.cs`:

```csharp
using System.Windows.Input;

namespace A2Ray.App.ViewModels;

public sealed class RelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public async void Execute(object? parameter) => await _execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
```

- [ ] **Step 2: Add node row and settings view models**

Create `src/A2Ray.App/ViewModels/NodeRowViewModel.cs`:

```csharp
using A2Ray.Core.Nodes;

namespace A2Ray.App.ViewModels;

public sealed record NodeRowViewModel(
    string Id,
    string Name,
    string Protocol,
    string Host,
    int Port,
    string Status,
    string Location,
    bool IsActive)
{
    public static NodeRowViewModel FromNode(ProxyNode node, string? activeNodeId)
    {
        var location = node.GeoLocation is null
            ? "未知"
            : string.Join(" - ", new[] { node.GeoLocation.Country, node.GeoLocation.Region, node.GeoLocation.City }.Where(part => !string.IsNullOrWhiteSpace(part)));

        return new NodeRowViewModel(
            node.Id,
            node.Name,
            node.Protocol.ToString(),
            node.Host,
            node.Port,
            node.Status.ToString(),
            location,
            node.Id == activeNodeId);
    }
}
```

Create `src/A2Ray.App/ViewModels/SettingsViewModel.cs`:

```csharp
using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;

namespace A2Ray.App.ViewModels;

public sealed class SettingsViewModel
{
    public bool StartWithWindows { get; set; }

    public bool UpdateSubscriptionsOnStart { get; set; }

    public SystemProxyMode SystemProxyMode { get; set; }

    public RouteMode RouteMode { get; set; }

    public bool HealthCheckEnabled { get; set; }

    public int HealthIntervalSeconds { get; set; }

    public bool LocationRestrictionEnabled { get; set; }

    public string AllowedLocationsText { get; set; } = "";
}
```

- [ ] **Step 3: Add main view model**

Create `src/A2Ray.App/ViewModels/MainViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using A2Ray.Core.Persistence;

namespace A2Ray.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private AppState _state = AppState.Empty;
    private string _statusText = "未连接";

    public MainViewModel()
    {
        RefreshCommand = new RelayCommand(() =>
        {
            StatusText = "订阅刷新将在服务接入后执行";
            return Task.CompletedTask;
        });
        ConnectCommand = new RelayCommand(() =>
        {
            StatusText = "连接将在代理核心接入后执行";
            return Task.CompletedTask;
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<NodeRowViewModel> Nodes { get; } = [];

    public SettingsViewModel Settings { get; } = new();

    public string SubscriptionUrl { get; set; } = "";

    public string StatusText
    {
        get => _statusText;
        set
        {
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public ICommand RefreshCommand { get; }

    public ICommand ConnectCommand { get; }

    public void LoadState(AppState state)
    {
        _state = state;
        Nodes.Clear();
        foreach (var node in state.Nodes.Select(node => NodeRowViewModel.FromNode(node, state.ActiveNodeId)))
        {
            Nodes.Add(node);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
```

- [ ] **Step 4: Replace `MainWindow.xaml`**

```xml
<Window x:Class="A2Ray.App.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="A2Ray" Height="720" Width="1080" MinHeight="560" MinWidth="860">
    <DockPanel Margin="12">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,12">
            <TextBox Width="520" Text="{Binding SubscriptionUrl, UpdateSourceTrigger=PropertyChanged}" />
            <Button Width="120" Margin="8,0,0,0" Command="{Binding RefreshCommand}" Content="更新订阅" />
            <Button Width="120" Margin="8,0,0,0" Command="{Binding ConnectCommand}" Content="连接" />
            <TextBlock Margin="16,4,0,0" Text="{Binding StatusText}" />
        </StackPanel>

        <Grid>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="300" />
            </Grid.ColumnDefinitions>

            <DataGrid Grid.Column="0" ItemsSource="{Binding Nodes}" AutoGenerateColumns="False" IsReadOnly="True">
                <DataGrid.Columns>
                    <DataGridTextColumn Header="名称" Binding="{Binding Name}" Width="2*" />
                    <DataGridTextColumn Header="协议" Binding="{Binding Protocol}" Width="90" />
                    <DataGridTextColumn Header="地址" Binding="{Binding Host}" Width="2*" />
                    <DataGridTextColumn Header="端口" Binding="{Binding Port}" Width="80" />
                    <DataGridTextColumn Header="位置" Binding="{Binding Location}" Width="2*" />
                    <DataGridTextColumn Header="状态" Binding="{Binding Status}" Width="120" />
                </DataGrid.Columns>
            </DataGrid>

            <StackPanel Grid.Column="1" Margin="12,0,0,0">
                <TextBlock Text="设置" FontSize="18" FontWeight="SemiBold" Margin="0,0,0,12" />
                <CheckBox Content="开机启动" IsChecked="{Binding Settings.StartWithWindows}" />
                <CheckBox Content="启动时更新订阅" IsChecked="{Binding Settings.UpdateSubscriptionsOnStart}" Margin="0,8,0,0" />
                <CheckBox Content="启用网络检测" IsChecked="{Binding Settings.HealthCheckEnabled}" Margin="0,8,0,0" />
                <TextBlock Text="检测间隔（秒）" Margin="0,16,0,4" />
                <TextBox Text="{Binding Settings.HealthIntervalSeconds}" />
                <TextBlock Text="系统代理模式" Margin="0,16,0,4" />
                <ComboBox SelectedItem="{Binding Settings.SystemProxyMode}" />
                <TextBlock Text="路由模式" Margin="0,16,0,4" />
                <ComboBox SelectedItem="{Binding Settings.RouteMode}" />
                <CheckBox Content="限制服务器地点" IsChecked="{Binding Settings.LocationRestrictionEnabled}" Margin="0,16,0,0" />
                <TextBlock Text="允许地点（每行一个）" Margin="0,12,0,4" />
                <TextBox Text="{Binding Settings.AllowedLocationsText}" AcceptsReturn="True" Height="100" />
            </StackPanel>
        </Grid>
    </DockPanel>
</Window>
```

- [ ] **Step 5: Replace `MainWindow.xaml.cs`**

```csharp
using System.Windows;
using A2Ray.App.ViewModels;

namespace A2Ray.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
```

- [ ] **Step 6: Build WPF shell**

Run:

```powershell
dotnet build src/A2Ray.App/A2Ray.App.csproj
```

Expected: build succeeds.

- [ ] **Step 7: Commit**

```powershell
git add src/A2Ray.App
git commit -m "feat: add initial WPF shell"
```

---

### Task 12: Wire App Orchestration

**Files:**
- Modify: `src/A2Ray.App/ViewModels/MainViewModel.cs`
- Modify: `src/A2Ray.App/App.xaml.cs`
- Modify: `src/A2Ray.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: services from previous tasks.
- Produces: app startup load, subscription refresh command, node connect command, proxy application, and state save.

- [ ] **Step 1: Replace `MainViewModel` constructor with injected services**

Modify `src/A2Ray.App/ViewModels/MainViewModel.cs` so the constructor accepts:

```csharp
public MainViewModel(
    JsonStateStore stateStore,
    SubscriptionService subscriptionService,
    IProxyCoreRunner proxyCoreRunner,
    SystemProxyManager systemProxyManager,
    StartupManager startupManager,
    TrayNotifier trayNotifier)
```

The command bodies must:

```csharp
RefreshCommand = new RelayCommand(RefreshSubscriptionsAsync);
ConnectCommand = new RelayCommand(ConnectFirstAvailableNodeAsync);
```

- [ ] **Step 2: Add refresh command implementation**

Add this method to `MainViewModel`:

```csharp
private async Task RefreshSubscriptionsAsync()
{
    if (string.IsNullOrWhiteSpace(SubscriptionUrl))
    {
        StatusText = "请输入订阅链接";
        return;
    }

    var subscription = new Subscription(
        Id: Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(SubscriptionUrl))).ToLowerInvariant(),
        Name: "默认订阅",
        Url: new Uri(SubscriptionUrl),
        LastUpdatedAt: null,
        StatusMessage: "",
        NodeCount: 0);

    var result = await _subscriptionService.UpdateAsync(subscription, CancellationToken.None);
    if (!result.Success)
    {
        StatusText = $"订阅更新失败：{result.Subscription.StatusMessage}";
        _trayNotifier.Notify("A2Ray", StatusText);
        return;
    }

    _state = _state with
    {
        Subscriptions = [result.Subscription],
        Nodes = result.Nodes
    };

    await _stateStore.SaveAsync(_state, CancellationToken.None);
    LoadState(_state);
    StatusText = $"订阅更新成功：{result.Nodes.Count} 个节点";
}
```

- [ ] **Step 3: Add connect command implementation**

Add this method to `MainViewModel`:

```csharp
private async Task ConnectFirstAvailableNodeAsync()
{
    var candidate = NodeSelector.NextCandidate(_state.Nodes, _state.ActiveNodeId, _state.Settings);
    if (candidate is null)
    {
        StatusText = "没有符合条件的节点";
        _trayNotifier.Notify("A2Ray", StatusText);
        return;
    }

    await _proxyCoreRunner.StartAsync(candidate, _state.Settings, CancellationToken.None);
    _systemProxyManager.Apply(_state.Settings.SystemProxyMode, httpPort: 10809);
    _startupManager.SetEnabled(_state.Settings.StartWithWindows);

    _state = _state with { ActiveNodeId = candidate.Id };
    await _stateStore.SaveAsync(_state, CancellationToken.None);
    LoadState(_state);
    StatusText = $"已连接：{candidate.Name}";
    _trayNotifier.Notify("A2Ray", StatusText);
}
```

- [ ] **Step 4: Compose services in `App.xaml.cs`**

Replace `src/A2Ray.App/App.xaml.cs` with:

```csharp
using System.Windows;
using A2Ray.App.ViewModels;
using A2Ray.App.Windows;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Subscriptions;

namespace A2Ray.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "A2Ray");
        var store = new JsonStateStore(Path.Combine(appData, "state.json"));
        var coreRunner = new ProxyCoreProcessRunner(
            Path.Combine(appData, "cores", "xray.exe"),
            Path.Combine(appData, "runtime", "config.json"));
        var registry = new RegistryGateway();
        var viewModel = new MainViewModel(
            store,
            new SubscriptionService(new HttpClient()),
            coreRunner,
            new SystemProxyManager(registry),
            new StartupManager(registry),
            new TrayNotifier());

        var window = new MainWindow(viewModel);
        window.Show();
    }
}
```

- [ ] **Step 5: Modify `MainWindow.xaml.cs` to accept the view model**

```csharp
using System.Windows;
using A2Ray.App.ViewModels;

namespace A2Ray.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
```

- [ ] **Step 6: Build**

Run:

```powershell
dotnet build A2Ray.sln
```

Expected: build succeeds.

- [ ] **Step 7: Commit**

```powershell
git add src/A2Ray.App
git commit -m "feat: wire desktop orchestration"
```

---

### Task 13: Add Diagnostics and Secret Redaction

**Files:**
- Create: `src/A2Ray.Core/Diagnostics/AppLogEntry.cs`
- Create: `src/A2Ray.Core/Diagnostics/LogSanitizer.cs`
- Create: `tests/A2Ray.Core.Tests/Diagnostics/LogSanitizerTests.cs`

**Interfaces:**
- Produces: `LogSanitizer.Redact(string message): string`.

- [ ] **Step 1: Write failing redaction tests**

Create `tests/A2Ray.Core.Tests/Diagnostics/LogSanitizerTests.cs`:

```csharp
using A2Ray.Core.Diagnostics;

namespace A2Ray.Core.Tests.Diagnostics;

public sealed class LogSanitizerTests
{
    [Fact]
    public void Redact_HidesSubscriptionQueryTokens()
    {
        var redacted = LogSanitizer.Redact("https://example.com/sub?token=secret-value");

        Assert.DoesNotContain("secret-value", redacted, StringComparison.Ordinal);
        Assert.Contains("token=***", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void Redact_HidesProxyUserInfo()
    {
        var redacted = LogSanitizer.Redact("vless://user-secret@example.com:443#US");

        Assert.DoesNotContain("user-secret", redacted, StringComparison.Ordinal);
        Assert.Contains("vless://***@example.com", redacted, StringComparison.Ordinal);
    }
}
```

- [ ] **Step 2: Implement diagnostics types**

Create `src/A2Ray.Core/Diagnostics/AppLogEntry.cs`:

```csharp
namespace A2Ray.Core.Diagnostics;

public sealed record AppLogEntry(DateTimeOffset Timestamp, string Level, string Message);
```

Create `src/A2Ray.Core/Diagnostics/LogSanitizer.cs`:

```csharp
using System.Text.RegularExpressions;

namespace A2Ray.Core.Diagnostics;

public static partial class LogSanitizer
{
    public static string Redact(string message)
    {
        var withoutUserInfo = ProxyUserInfoRegex().Replace(message, "$1://***@$2");
        return TokenRegex().Replace(withoutUserInfo, "$1=***");
    }

    [GeneratedRegex("(vmess|vless|trojan|ss)://([^@]+)@([^\\s#?]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ProxyUserInfoRegex();

    [GeneratedRegex("(token|key|secret|password)=([^&\\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex TokenRegex();
}
```

- [ ] **Step 3: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter LogSanitizerTests
```

Expected: pass.

- [ ] **Step 4: Commit**

```powershell
git add src/A2Ray.Core/Diagnostics tests/A2Ray.Core.Tests/Diagnostics/LogSanitizerTests.cs
git commit -m "feat: redact sensitive log data"
```

---

### Task 14: Add Geo IP Lookup and Cache

**Files:**
- Create: `src/A2Ray.Core/Geo/IGeoLookupService.cs`
- Create: `src/A2Ray.Core/Geo/HttpGeoLookupService.cs`
- Create: `src/A2Ray.Core/Geo/GeoLocationCache.cs`
- Create: `tests/A2Ray.Core.Tests/Geo/HttpGeoLookupServiceTests.cs`
- Create: `tests/A2Ray.Core.Tests/Geo/GeoLocationCacheTests.cs`

**Interfaces:**
- Consumes: outlet IP address string.
- Produces: `IGeoLookupService.LookupAsync(string ipAddress, CancellationToken cancellationToken): Task<GeoLocation?>` and `GeoLocationCache.GetOrLookupAsync(...)`.

- [ ] **Step 1: Write failing HTTP geolocation tests**

Create `tests/A2Ray.Core.Tests/Geo/HttpGeoLookupServiceTests.cs`:

```csharp
using System.Net;
using A2Ray.Core.Geo;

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
```

- [ ] **Step 2: Write failing cache tests**

Create `tests/A2Ray.Core.Tests/Geo/GeoLocationCacheTests.cs`:

```csharp
using A2Ray.Core.Geo;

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
```

- [ ] **Step 3: Implement geolocation lookup interfaces**

Create `src/A2Ray.Core/Geo/IGeoLookupService.cs`:

```csharp
namespace A2Ray.Core.Geo;

public interface IGeoLookupService
{
    Task<GeoLocation?> LookupAsync(string ipAddress, CancellationToken cancellationToken);
}
```

Create `src/A2Ray.Core/Geo/HttpGeoLookupService.cs`:

```csharp
using System.Text.Json;

namespace A2Ray.Core.Geo;

public sealed class HttpGeoLookupService : IGeoLookupService
{
    private readonly HttpClient _httpClient;
    private readonly Func<string, Uri> _endpointFactory;

    public HttpGeoLookupService(HttpClient httpClient, Func<string, Uri> endpointFactory)
    {
        _httpClient = httpClient;
        _endpointFactory = endpointFactory;
    }

    public async Task<GeoLocation?> LookupAsync(string ipAddress, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(_endpointFactory(ipAddress), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;

        var country = ReadString(root, "country_name") ?? ReadString(root, "country");
        if (string.IsNullOrWhiteSpace(country))
        {
            return null;
        }

        return new GeoLocation(
            Country: country,
            Region: ReadString(root, "region") ?? ReadString(root, "regionName"),
            City: ReadString(root, "city"),
            Asn: ReadString(root, "asn") ?? ReadString(root, "org"));
    }

    private static string? ReadString(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
```

Create `src/A2Ray.Core/Geo/GeoLocationCache.cs`:

```csharp
namespace A2Ray.Core.Geo;

public sealed class GeoLocationCache
{
    private readonly IGeoLookupService _lookupService;
    private readonly Dictionary<string, GeoLocation> _cache = new(StringComparer.OrdinalIgnoreCase);

    public GeoLocationCache(IGeoLookupService lookupService)
    {
        _lookupService = lookupService;
    }

    public async Task<GeoLocation?> GetOrLookupAsync(string ipAddress, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(ipAddress, out var cached))
        {
            return cached;
        }

        var location = await _lookupService.LookupAsync(ipAddress, cancellationToken);
        if (location is not null)
        {
            _cache[ipAddress] = location;
        }

        return location;
    }
}
```

- [ ] **Step 4: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter "HttpGeoLookupServiceTests|GeoLocationCacheTests"
```

Expected: pass.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.Core/Geo/IGeoLookupService.cs src/A2Ray.Core/Geo/HttpGeoLookupService.cs src/A2Ray.Core/Geo/GeoLocationCache.cs tests/A2Ray.Core.Tests/Geo/HttpGeoLookupServiceTests.cs tests/A2Ray.Core.Tests/Geo/GeoLocationCacheTests.cs
git commit -m "feat: add geo ip lookup cache"
```

---

### Task 15: Add Runtime Health Monitor

**Files:**
- Create: `src/A2Ray.Core/Selection/RuntimeMonitor.cs`
- Create: `tests/A2Ray.Core.Tests/Selection/RuntimeMonitorTests.cs`

**Interfaces:**
- Consumes: `HealthCheckService`, `FailoverCoordinator`, `IProxyCoreRunner`, `AppState`.
- Produces: `RuntimeMonitor.RunOnceAsync(AppState state, CancellationToken cancellationToken): Task<RuntimeMonitorResult>`.

- [ ] **Step 1: Write failing runtime monitor tests**

Create `tests/A2Ray.Core.Tests/Selection/RuntimeMonitorTests.cs`:

```csharp
using A2Ray.Core.Health;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Selection;

namespace A2Ray.Core.Tests.Selection;

public sealed class RuntimeMonitorTests
{
    [Fact]
    public async Task RunOnceAsync_SwitchesNodeWhenHealthFails()
    {
        var node1 = new ProxyNode("1", "Bad", ProxyProtocol.Vless, "bad.example", 443, "sub", "vless://bad");
        var node2 = new ProxyNode("2", "Good", ProxyProtocol.Vless, "good.example", 443, "sub", "vless://good");
        var state = AppState.Empty with { Nodes = [node1, node2], ActiveNodeId = "1" };
        var runner = new FakeRunner();
        var monitor = new RuntimeMonitor(
            new HealthCheckService(new FakeProbe(false)),
            new FailoverCoordinator(),
            runner);

        var result = await monitor.RunOnceAsync(state, CancellationToken.None);

        Assert.True(result.SwitchedNode);
        Assert.Equal("2", result.ActiveNodeId);
        Assert.Equal("2", runner.StartedNodeId);
    }

    private sealed class FakeProbe : IHealthProbe
    {
        private readonly bool _available;

        public FakeProbe(bool available)
        {
            _available = available;
        }

        public Task<HealthCheckResult> CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HealthCheckResult(_available, target, _available ? "OK" : "Failed"));
        }
    }

    private sealed class FakeRunner : IProxyCoreRunner
    {
        public string? StartedNodeId { get; private set; }

        public Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
        {
            StartedNodeId = node.Id;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
```

- [ ] **Step 2: Implement runtime monitor**

Create `src/A2Ray.Core/Selection/RuntimeMonitor.cs`:

```csharp
using A2Ray.Core.Health;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;

namespace A2Ray.Core.Selection;

public sealed record RuntimeMonitorResult(
    bool HealthAvailable,
    bool SwitchedNode,
    bool ShouldUpdateSubscriptions,
    string? ActiveNodeId,
    string Message);

public sealed class RuntimeMonitor
{
    private readonly HealthCheckService _healthCheckService;
    private readonly FailoverCoordinator _failoverCoordinator;
    private readonly IProxyCoreRunner _proxyCoreRunner;

    public RuntimeMonitor(
        HealthCheckService healthCheckService,
        FailoverCoordinator failoverCoordinator,
        IProxyCoreRunner proxyCoreRunner)
    {
        _healthCheckService = healthCheckService;
        _failoverCoordinator = failoverCoordinator;
        _proxyCoreRunner = proxyCoreRunner;
    }

    public async Task<RuntimeMonitorResult> RunOnceAsync(AppState state, CancellationToken cancellationToken)
    {
        var health = await _healthCheckService.CheckAsync(state.Settings.HealthCheck, cancellationToken);
        if (health.Available)
        {
            return new RuntimeMonitorResult(true, false, false, state.ActiveNodeId, health.Message);
        }

        var decision = _failoverCoordinator.DecideNext(state.Nodes, state.ActiveNodeId, state.Settings);
        if (decision.Candidate is null)
        {
            return new RuntimeMonitorResult(false, false, decision.ShouldUpdateSubscriptions, state.ActiveNodeId, decision.Message);
        }

        await _proxyCoreRunner.StartAsync(decision.Candidate, state.Settings, cancellationToken);
        return new RuntimeMonitorResult(false, true, false, decision.Candidate.Id, decision.Message);
    }
}
```

- [ ] **Step 3: Run tests**

Run:

```powershell
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj --filter RuntimeMonitorTests
```

Expected: pass.

- [ ] **Step 4: Commit**

```powershell
git add src/A2Ray.Core/Selection/RuntimeMonitor.cs tests/A2Ray.Core.Tests/Selection/RuntimeMonitorTests.cs
git commit -m "feat: monitor health and switch nodes"
```

---

### Task 16: Wire Startup Update and Periodic Health Monitoring

**Files:**
- Modify: `src/A2Ray.App/ViewModels/MainViewModel.cs`
- Modify: `src/A2Ray.App/App.xaml.cs`

**Interfaces:**
- Consumes: `RuntimeMonitor`, `JsonStateStore`, `SubscriptionService`.
- Produces: `MainViewModel.InitializeAsync(CancellationToken)` and a WPF timer that runs health monitoring at the configured interval.

- [ ] **Step 1: Add initialization method to `MainViewModel`**

Add this method to `src/A2Ray.App/ViewModels/MainViewModel.cs`:

```csharp
public async Task InitializeAsync(CancellationToken cancellationToken)
{
    _state = await _stateStore.LoadAsync(cancellationToken);

    if (_state.Settings.UpdateSubscriptionsOnStart && _state.Subscriptions.Count > 0)
    {
        var updatedSubscriptions = new List<Subscription>();
        var updatedNodes = new List<ProxyNode>();

        foreach (var subscription in _state.Subscriptions)
        {
            var result = await _subscriptionService.UpdateAsync(subscription, cancellationToken);
            updatedSubscriptions.Add(result.Subscription);
            if (result.Success)
            {
                updatedNodes.AddRange(result.Nodes);
            }
        }

        if (updatedNodes.Count > 0 || _state.Settings.ContinueWithCachedNodesWhenStartupUpdateFails)
        {
            _state = _state with
            {
                Subscriptions = updatedSubscriptions,
                Nodes = updatedNodes.Count > 0 ? updatedNodes : _state.Nodes
            };
            await _stateStore.SaveAsync(_state, cancellationToken);
        }
    }

    LoadState(_state);
}
```

- [ ] **Step 2: Add monitor tick method to `MainViewModel`**

Add a `RuntimeMonitor _runtimeMonitor` field and constructor parameter, then add:

```csharp
public async Task RunHealthMonitorOnceAsync(CancellationToken cancellationToken)
{
    if (!_state.Settings.HealthCheck.Enabled || string.IsNullOrWhiteSpace(_state.ActiveNodeId))
    {
        return;
    }

    var result = await _runtimeMonitor.RunOnceAsync(_state, cancellationToken);
    if (result.SwitchedNode)
    {
        _state = _state with { ActiveNodeId = result.ActiveNodeId };
        await _stateStore.SaveAsync(_state, cancellationToken);
        LoadState(_state);
        StatusText = result.Message;
        _trayNotifier.Notify("A2Ray", result.Message);
    }

    if (result.ShouldUpdateSubscriptions)
    {
        StatusText = "所有本地节点不可用，正在更新订阅";
        await RefreshExistingSubscriptionsAsync(cancellationToken);
    }
}
```

Also add:

```csharp
private async Task RefreshExistingSubscriptionsAsync(CancellationToken cancellationToken)
{
    var updatedSubscriptions = new List<Subscription>();
    var updatedNodes = new List<ProxyNode>();

    foreach (var subscription in _state.Subscriptions)
    {
        var result = await _subscriptionService.UpdateAsync(subscription, cancellationToken);
        updatedSubscriptions.Add(result.Subscription);
        if (result.Success)
        {
            updatedNodes.AddRange(result.Nodes);
        }
    }

    _state = _state with
    {
        Subscriptions = updatedSubscriptions,
        Nodes = updatedNodes.Count > 0 ? updatedNodes : _state.Nodes
    };
    await _stateStore.SaveAsync(_state, cancellationToken);
    LoadState(_state);
}
```

- [ ] **Step 3: Start initialization and timer from `App.xaml.cs`**

Change `OnStartup` to `protected override async void OnStartup(StartupEventArgs e)`, then after constructing `viewModel` in `src/A2Ray.App/App.xaml.cs`, add:

```csharp
await viewModel.InitializeAsync(CancellationToken.None);

var timer = new System.Windows.Threading.DispatcherTimer
{
    Interval = viewModel.CurrentHealthInterval
};
timer.Tick += async (_, _) => await viewModel.RunHealthMonitorOnceAsync(CancellationToken.None);
timer.Start();
```

Add this property to `MainViewModel`:

```csharp
public TimeSpan CurrentHealthInterval => _state.Settings.HealthCheck.Interval;
```

- [ ] **Step 4: Build**

Run:

```powershell
dotnet build A2Ray.sln
```

Expected: build succeeds.

- [ ] **Step 5: Commit**

```powershell
git add src/A2Ray.App/ViewModels/MainViewModel.cs src/A2Ray.App/App.xaml.cs
git commit -m "feat: wire startup update and health monitor"
```

---

### Task 17: Add README and MVP Validation Checklist

**Files:**
- Create: `README.md`
- Modify: `docs/superpowers/specs/2026-07-17-a2ray-initial-prd-design.md`

**Interfaces:**
- Produces: user-facing repo overview and local validation steps.

- [ ] **Step 1: Create `README.md`**

```markdown
# A2Ray

A2Ray is a Windows-only lightweight VPN/proxy client inspired by the core daily workflow of v2rayN.

## MVP Scope

- Add subscription links and parse common v2rayN-style node links.
- Manage nodes locally.
- Configure Windows system proxy behavior.
- Switch between bypass-mainland, global, and blacklist routing modes.
- Restrict node selection by outlet IP location.
- Run health checks and select the next usable node when the current node fails.

## Tech Stack

- .NET 8
- WPF
- xUnit
- xray-core-compatible JSON configuration

## Local Development

```powershell
dotnet restore A2Ray.sln
dotnet build A2Ray.sln
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj
dotnet run --project src/A2Ray.App/A2Ray.App.csproj
```

## Runtime Core

The MVP expects an xray-compatible executable at:

```text
%APPDATA%\A2Ray\cores\xray.exe
```

The generated runtime config is written to:

```text
%APPDATA%\A2Ray\runtime\config.json
```
```

- [ ] **Step 2: Run full verification**

Run:

```powershell
dotnet format A2Ray.sln --verify-no-changes
dotnet build A2Ray.sln
dotnet test tests/A2Ray.Core.Tests/A2Ray.Core.Tests.csproj
```

Expected:

- `dotnet format` reports no formatting changes required.
- `dotnet build` succeeds.
- `dotnet test` succeeds.

- [ ] **Step 3: Commit**

```powershell
git add README.md docs/superpowers/specs/2026-07-17-a2ray-initial-prd-design.md
git commit -m "docs: add MVP development guide"
```

---

## Plan Self-Review

Spec coverage:

- Subscription management is covered by Tasks 2, 3, 6, 11, and 12.
- Node list display is covered by Tasks 1, 2, 3, 8, and 11.
- Windows startup is covered by Task 10 and wired in Task 12.
- Three system proxy modes are modeled in Task 1 and applied in Task 10.
- Three route modes and editable blacklist primitives are covered by Tasks 1, 5, and 9.
- IP geolocation data model, lookup, cache, and location matching are covered by Tasks 1, 4, and 14.
- Network detection is covered by Task 7, failover selection is covered by Task 8, and periodic monitor wiring is covered by Tasks 15 and 16.
- Startup subscription update is modeled in Task 1, surfaced in Task 11, and wired in Task 16.
- Multi-location allow-list behavior is covered by Task 4.
- Notifications and log redaction are covered by Tasks 10 and 13.

Type consistency:

- `ProxyNode`, `AppSettings`, `AppState`, `Subscription`, `RouteMode`, and `HealthCheckOptions` are defined in Task 1 and reused consistently.
- `NodeSelector.NextCandidate` is defined in Task 8 and called in Task 12.
- `CoreConfigRenderer.Render` is defined in Task 9 and used by `ProxyCoreProcessRunner`.
- `SystemProxyManager.Apply` and `StartupManager.SetEnabled` are defined in Task 10 and called in Task 12.

Execution notes:

- This plan creates the MVP structure, local behavior, startup refresh, health monitoring, and Windows integration first.
- Follow-up plans should cover real xray/v2ray/sing-box protocol config fidelity, UI refinement, installer packaging, and release workflow.
