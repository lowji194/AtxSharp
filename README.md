# AtxSharp v2

[![Core CI](https://github.com/lowji194/AtxSharp/actions/workflows/core-ci.yml/badge.svg)](https://github.com/lowji194/AtxSharp/actions/workflows/core-ci.yml)
[Tiếng Việt](README-VI.md) · [Documentation](docs/V2.md) · [Legacy v1](https://github.com/lowji194/AtxSharp/tree/legacy/v1)

AtxSharp is a C# library for authorized Android UI testing and device management using Android SDK Platform Tools (ADB).

**Version 2.0.0-preview.2** — new asynchronous API, no Appium server, Python, root or legacy atx-agent required.

## Multi-device workflows

Use a shared DeviceManager with bounded concurrency and per-serial workflow locking. See [multi-device orchestration](docs/MultiDevice.md).

## Features

- Device enumeration and online status; explicit device serial per command.
- XML UI hierarchy, resource ID, text, class, description and XPath selectors.
- Validated bounds, coordinate taps, long presses, swipes, Back and Home.
- Atomic selector-to-tap operation (requires a unique enabled match).
- Public HTTP(S) link navigation and binary PNG screenshots.
- Configured screen size, cancellation and command deadlines.
- Regression checks and Windows/Linux CI.

## Requirements

.NET 8 SDK or newer; Android SDK Platform Tools on PATH; authorized ADB connection.

## Build and check

```sh
dotnet build src/AtxSharp.Core/AtxSharp.Core.csproj -c Release
dotnet run --project tests/AtxSharp.Core.SmokeTests -c Release
```

Reference the Core project from your .NET application:

```csharp
using AtxSharp.Core;

var manager = new DeviceManager(new AdbTransport());
foreach (var device in await manager.ListAsync())
    Console.WriteLine($"{device.Serial}: {device.State}");

var driver = manager.Open("YOUR_AUTHORIZED_DEVICE_SERIAL");
await driver.TapAsync(By.Id("com.example:id/confirm"));
await File.WriteAllBytesAsync("screen.png", await driver.ScreenshotAsync());
```

Use your own test app and replace the example serial and resource ID. Use one driver per device. The selector-to-tap lock does not prevent external UI changes. Verify resulting screen state before subsequent actions.

## Migration

The previous source, demo and binaries are preserved on [legacy/v1](https://github.com/lowji194/AtxSharp/tree/legacy/v1). v2 is not API-compatible with v1. Replace AtxAgentDriver with AndroidDriver and use the new async methods. XPath operates on raw Android XML node elements. See [migration guide](docs/V2.md).

## Status

Preview, not a production release. The core uses portable ADB shell uiautomator dump rather than a persistent UiAutomator2 instrumentation service. Real-device compatibility, latency and reconnect behavior need acceptance testing. Unicode text entry, streaming, backup management and desktop UI are not implemented yet. No claims of bypassing platform integrity checks.

MIT license.
