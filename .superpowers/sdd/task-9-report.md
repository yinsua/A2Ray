# Task 9 Report: Render Proxy-Core Configuration

## Status

Completed.

## Delivered

- Added `CoreConfigRenderer.Render` to generate indented JSON with SOCKS and HTTP loopback inbounds, the selected proxy node's host and port, direct/block outbounds, and routing for Global, Blacklist, and BypassMainland modes.
- Added `IProxyCoreRunner` with asynchronous start and stop operations.
- Added `ProxyCoreProcessRunner`, which stops any existing process, renders the MVP configuration to disk, and launches the configured core executable.
- Added renderer tests covering inbound port/node inclusion and global routing.

## TDD Evidence

1. Added `CoreConfigRendererTests` before proxy-core production code.
2. Ran the focused test command. It failed at compile time because `A2Ray.Core.ProxyCore` and `CoreConfigRenderer` did not yet exist. The test project convention also required adding its standard `using Xunit;` import.
3. Implemented the required proxy-core files.
4. Re-ran the focused tests successfully.

## Verification

Focused renderer tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter CoreConfigRendererTests
```

Result: 2 passed, 0 failed.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: 39 passed, 0 failed.

`git diff --check` completed without whitespace errors.

## Scope Note

The renderer intentionally remains MVP-only. It models the selected node's protocol, host, and port without parsing raw subscription links or adding protocol-specific credentials, transports, TLS, or other full-fidelity configuration. The raw link is not written into the generated JSON.

## Reviewer Findings Follow-up

- `ProxyCoreProcessRunner.StopAsync` now kills a running core process and awaits `WaitForExitAsync` with the supplied cancellation token before disposal. This prevents a restart from launching a new process while the prior one is still exiting.
- Filename-only configuration paths no longer attempt to create an empty directory name.
- Renderer tests now assert parsed JSON for bypass-mainland and blacklist routes, and verify that `RawLink` is absent from the rendered configuration.
- Added a filename-only configuration path test that verifies rendering and writing succeed before the deliberately missing executable is launched; it does not launch a proxy binary.

Direct restart-lifecycle unit coverage is not practical with the current runner without introducing a process abstraction or launching a real child process: `Process.Start` is static and the runner stores a concrete `Process`. The implementation uses the framework's `WaitForExitAsync(cancellationToken)` directly, and the focused tests cover the testable path-handling behavior without a proxy binary.

### Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter "FullyQualifiedName~ProxyCore"
```

Result: Passed - Failed: 0, Passed: 5, Skipped: 0, Total: 5, Duration: 5 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: Passed - Failed: 0, Passed: 42, Skipped: 0, Total: 42, Duration: 112 ms.

`git diff --check` completed successfully.

## Second Re-review Follow-up

- Blacklist routing now appends a direct TCP/UDP catch-all after the explicit proxy rules, so unmatched traffic no longer falls through to the proxy outbound.
- Blacklist domain and wildcard entries are emitted under `domain`; literal IP and CIDR entries are emitted under `ip`.
- Added a Windows-only lifecycle test that launches a live temporary batch child, restarts it through a second `StartAsync`, verifies the first process exits, stops the second process, and performs defensive process-tree cleanup.
- `ProxyCoreProcessRunner` retains process ownership until a non-cancelable post-kill `WaitForExitAsync` completes, preventing cancellation from losing the process handle before restart.

### Second Re-review Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter "FullyQualifiedName~ProxyCore"
```

Result: Passed - Failed: 0, Passed: 7, Skipped: 0, Total: 7, Duration: 233 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: Passed - Failed: 0, Passed: 44, Skipped: 0, Total: 44, Duration: 269 ms.

## Final Reviewer Follow-up

- Exact blacklist domains now render as Xray `full:` domain rules.
- Explicit Xray `domain:`, `full:`, `regexp:`, and `geosite:` rules remain unchanged.
- Wildcard app rules render as escaped `regexp:` rules that require at least one label before the suffix, preserving the app rule's exclusion of the bare suffix.
- Blacklist IP/CIDR placement and the direct TCP/UDP fallback remain covered by parsed JSON assertions.

### Final Reviewer Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter "FullyQualifiedName~ProxyCore"
```

Result: Passed - Failed: 0, Passed: 11, Skipped: 0, Total: 11, Duration: 241 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: Passed - Failed: 0, Passed: 48, Skipped: 0, Total: 48, Duration: 322 ms.

## IP/CIDR Blacklist Resolution Follow-up

- Blacklist routing keeps `AsIs` when every user rule is domain-based.
- When any blacklist rule is a literal IP address or CIDR, routing now uses `IPOnDemand`, allowing Xray to resolve hostname traffic before evaluating the rendered `ip` rule.
- Parsed JSON coverage asserts the IP/CIDR strategy, the `ip` fields, and the direct TCP/UDP fallback.

### IP/CIDR Blacklist Resolution Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter "FullyQualifiedName~ProxyCore"
```

Result: Passed - Failed: 0, Passed: 11, Skipped: 0, Total: 11, Duration: 264 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: Passed - Failed: 0, Passed: 48, Skipped: 0, Total: 48, Duration: 320 ms.

## CIDR Validation Mismatch Follow-up

- `CoreConfigRenderer` now validates every blacklist rule through `BlacklistRule.Parse` before classifying it as an Xray `ip` or `domain` rule.
- Invalid CIDR rules now throw `ArgumentException` during rendering rather than being emitted into Xray configuration.
- Added renderer coverage for an out-of-range IPv4 prefix (`1.2.3.4/33`) and a non-numeric prefix (`1.2.3.4/not-a-prefix`).

### CIDR Validation Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter "FullyQualifiedName~ProxyCore"
```

Result: Passed - Failed: 0, Passed: 13, Skipped: 0, Total: 13, Duration: 278 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: Passed - Failed: 0, Passed: 50, Skipped: 0, Total: 50, Duration: 243 ms.

## Final Normalization Bug Fix

- Blacklist rules are now trimmed once before both IP/domain classification and Xray rendering, so padded IPv4, CIDR, and domain rules emit normalized values.
- Added regression coverage for padded IPv4, CIDR, and domain blacklist rules.

### Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --filter "FullyQualifiedName~ProxyCore"
```

Result: Passed - Failed: 0, Passed: 14, Skipped: 0, Total: 14, Duration: 200 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj
```

Result: Passed - Failed: 0, Passed: 51, Skipped: 0, Total: 51, Duration: 259 ms.

## Task 9 Advanced Regexp Rule Classification Fix

- `CoreConfigRenderer.IsIpRule` now recognizes explicit Xray domain prefixes before CIDR parsing, so slash-containing `domain:`, `full:`, `regexp:`, and `geosite:` rules remain domain rules unchanged after trimming.
- Added regression coverage for `regexp:^api/foo$`, asserting it renders unchanged under `domain` without throwing.

### Exact Verification Results

Focused ProxyCore tests:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --no-restore --filter 'FullyQualifiedName~ProxyCore'
```

Result: Passed - Failed: 0, Passed: 15, Skipped: 0, Total: 15, Duration: 352 ms.

Full core test project:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' test tests\A2Ray.Core.Tests\A2Ray.Core.Tests.csproj --no-restore
```

Result: Passed - Failed: 0, Passed: 52, Skipped: 0, Total: 52, Duration: 275 ms.
