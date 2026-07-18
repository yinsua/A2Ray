# Task 11 Report: Build WPF Shell and View Models

## Implemented

- Added `RelayCommand` for asynchronous WPF command execution.
- Added node-row and settings view models.
- Added `MainViewModel` with node loading, status updates, refresh/connect commands, and bindable proxy and route mode enum collections.
- Replaced the main window with an operational WPF shell for subscription input, node display, connection controls, and settings.
- Bound the main window to `MainViewModel`.

## Verification

Ran:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' build src/A2Ray.App/A2Ray.App.csproj
```

Result: succeeded with 0 warnings and 0 errors.

## Commit

- `44e3a41 feat: add initial WPF shell`

## Notes

- The proxy-mode and route-mode ComboBoxes use enum value collections exposed by `MainViewModel`, so they render selectable valid choices.
- The supplied Task 11 code did not require an App startup behavior change; `App.xaml` and `App.xaml.cs` remain compatible with the new `MainWindow` shell.

## Reviewer Finding Fix

- Replaced the fixed-width top `StackPanel` with a responsive `Grid`.
- The URL input now shrinks with available space, while the fixed command buttons retain their widths and status text wraps in its own column.

## Verification After Fix

Ran:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' build src/A2Ray.App/A2Ray.App.csproj
```

Result:

```text
  正在确定要还原的项目…
  所有项目均是最新的，无法还原。
  A2Ray.Core -> D:\code\A2Ray\.worktrees\a2ray-mvp\src\A2Ray.Core\bin\Debug\net8.0-windows\A2Ray.Core.dll
  A2Ray.App -> D:\code\A2Ray\.worktrees\a2ray-mvp\src\A2Ray.App\bin\Debug\net8.0-windows\A2Ray.App.dll

已成功生成。
    0 个警告
    0 个错误

已用时间 00:00:14.52
```

Ran:

```powershell
& 'D:\code\A2Ray\.dotnet\dotnet.exe' build A2Ray.sln
```

Result:

```text
  正在确定要还原的项目…
  所有项目均是最新的，无法还原。
  A2Ray.Core -> D:\code\A2Ray\.worktrees\a2ray-mvp\src\A2Ray.Core\bin\Debug\net8.0-windows\A2Ray.Core.dll
  A2Ray.App -> D:\code\A2Ray\.worktrees\a2ray-mvp\src\A2Ray.App\bin\Debug\net8.0-windows\A2Ray.App.dll
  A2Ray.App.Tests -> D:\code\A2Ray\.worktrees\a2ray-mvp\tests\A2Ray.App.Tests\bin\Debug\net8.0-windows\A2Ray.App.Tests.dll
  A2Ray.Core.Tests -> D:\code\A2Ray\.worktrees\a2ray-mvp\tests\A2Ray.Core.Tests\bin\Debug\net8.0-windows\A2Ray.Core.Tests.dll

已成功生成。
    0 个警告
    0 个错误

已用时间 00:00:06.44
```
