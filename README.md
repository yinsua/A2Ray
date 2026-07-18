# A2Ray

A2Ray is a Windows-only lightweight VPN/proxy client inspired by the core daily workflow of v2rayN.

## MVP Scope

- Add subscription links and parse common VMess, VLESS, Trojan, and Shadowsocks links, including common authentication and transport fields.
- Manage nodes locally.
- Configure Windows system proxy behavior.
- Switch between bypass-mainland, global, and blacklist routing modes.
- Restrict node selection by outlet IP location.
- Run health checks and select the next usable node when the current node fails.

The MVP provides lightweight in-app status diagnostics with secret redaction. It does not include a persistent logging pipeline, advanced transport coverage, or the full v2rayN feature set.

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
