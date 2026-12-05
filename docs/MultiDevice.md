# Multi-device orchestration

AtxSharp's current ADB backend does not start Appium servers, create systemPort bindings, or reserve host ports per device. It uses the existing ADB server (normally TCP 5037) and explicit serial routing. A future forwarding backend must manage its own port leases; this release does not implement that backend.

Create one shared DeviceManager for your application, with a configurable upper bound on concurrent workflows (default 8). Each serial has one cached AndroidDriver and a separate workflow gate. Individual driver operations also have an internal command gate.

```csharp
using AtxSharp.Core;

var manager = new DeviceManager(new AdbTransport(), maxConcurrentWorkflows: 8);
var online = (await manager.ListAsync())
    .Where(device => device.State == "device")
    .Select(device => device.Serial);

var results = await manager.RunBatchAsync(online, async (driver, ct) =>
{
    var size = await driver.GetScreenSizeAsync(ct);
    Console.WriteLine($"{driver.Serial}: {size.Width}x{size.Height}");
    var png = await driver.ScreenshotAsync(ct);
    // Handle authorized test screenshots here.
});

foreach (var result in results)
    Console.WriteLine($"{result.Serial}: {result.Succeeded}");
```

Use RunExclusiveAsync for one complete workflow and pass its cancellation token to every awaited operation. RunBatchAsync removes duplicate serials and returns one outcome per device. Caller cancellation propagates; an ordinary device error is returned without stopping the other devices.

## Limits

- Gates apply only within a single manager instance in one host process. Direct calls through Open() outside a workflow can interleave between workflow commands; use the managed API consistently. External ADB clients, physical input and other processes are not controlled.
- Nested workflows on the same manager are rejected. Do not launch unawaited operations from the callback. A callback that ignores cancellation cannot be forcibly stopped.
- Cached entries live for the manager lifetime. Use one manager for a known fleet; no automatic eviction while commands may be running.
- No automatic retry of mutating operations, no server restart, and no force-closing other applications' processes.
- Smoke checks use synthetic serials and no real phones. Benchmark USB throughput and memory on actual devices before choosing a concurrency limit.
