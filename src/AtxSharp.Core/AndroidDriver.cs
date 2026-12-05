using System.Globalization;
using System.Text.RegularExpressions;

namespace AtxSharp.Core;

public sealed class AndroidDriver
{
    private readonly IAdbTransport _transport;
    private readonly SemaphoreSlim _gate = new(1, 1);
    public string Serial { get; }

    public AndroidDriver(IAdbTransport transport, string serial)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        _transport = transport;
        Serial = serial;
    }

    private async Task<byte[]> RunAsync(CancellationToken ct, params string[] arguments)
        => await _transport.ExecuteAsync(["-s", Serial, .. arguments], ct).ConfigureAwait(false);

    private async Task<string> ShellAsync(CancellationToken ct, string command)
        => AdbTransport.Decode(await RunAsync(ct, "shell", command).ConfigureAwait(false));

    private static string Quote(string value)
    {
        if (value.Contains('\0') || value.Contains('\r') || value.Contains('\n'))
            throw new ArgumentException("Invalid shell argument.");
        return "'" + value.Replace("'", "'\"'\"'") + "'";
    }

    private async Task<T> LockedAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try { return await action().ConfigureAwait(false); }
        finally { _gate.Release(); }
    }

    public Task<string> GetPageSourceAsync(CancellationToken ct = default)
        => LockedAsync(() => DumpAsync(ct), ct);

    private async Task<string> DumpAsync(CancellationToken ct)
    {
        // Unique path prevents accidentally reading a stale dump after a failed command.
        var path = "/data/local/tmp/atxsharp-" + Guid.NewGuid().ToString("N") + ".xml";
        try
        {
            var status = await ShellAsync(ct, "uiautomator dump " + path).ConfigureAwait(false);
            if (status.Contains("ERROR", StringComparison.OrdinalIgnoreCase))
                throw new AdbException("UI dump failed: " + status);
            var xml = await ShellAsync(ct, "cat " + path).ConfigureAwait(false);
            _ = new UiHierarchy(xml); // Validate before returning.
            return xml;
        }
        finally
        {
            try
            {
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await ShellAsync(cleanup.Token, "rm -f " + path).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is AdbException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
            {
                // Cleanup is best-effort; preserve the original failure.
            }
        }
    }

    public async Task<IReadOnlyList<UiElement>> FindElementsAsync(By by, CancellationToken ct = default)
        => new UiHierarchy(await GetPageSourceAsync(ct).ConfigureAwait(false)).FindAll(by);

    public async Task<UiElement> FindElementAsync(By by, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        var duration = timeout ?? TimeSpan.FromSeconds(30);
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(duration);
        try
        {
            while (true)
            {
                var elements = await FindElementsAsync(by, deadline.Token).ConfigureAwait(false);
                if (elements.Count > 0) return elements[0];
                await Task.Delay(400, deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Element not found within the deadline.");
        }
    }

    public Task TapAsync(int x, int y, CancellationToken ct = default)
    {
        ValidatePoint(x, y);
        return LockedAsync(() => ShellAsync(ct, FormattableString.Invariant($"input tap {x} {y}")), ct);
    }

    public Task TapAsync(UiElement element, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!element.Enabled || !element.Bounds.IsValid) throw new InvalidOperationException("Element is not enabled or has invalid bounds.");
        return TapAsync(element.Bounds.CenterX, element.Bounds.CenterY, ct);
    }

    public Task SwipeAsync(int x1, int y1, int x2, int y2, int durationMs = 300, CancellationToken ct = default)
    {
        ValidatePoint(x1, y1);
        ValidatePoint(x2, y2);
        if (durationMs is < 1 or > 60000) throw new ArgumentOutOfRangeException(nameof(durationMs));
        return LockedAsync(() => ShellAsync(ct, FormattableString.Invariant($"input swipe {x1} {y1} {x2} {y2} {durationMs}")), ct);
    }

    /// <summary>Long press expressed as a stationary swipe.</summary>
    public Task LongTapAsync(int x, int y, int durationMs = 1000, CancellationToken ct = default)
        => SwipeAsync(x, y, x, y, durationMs, ct);

    /// <summary>Returns the configured physical or override display size, not rotation-adjusted UI bounds.</summary>
    public Task<(int Width, int Height)> GetScreenSizeAsync(CancellationToken ct = default)
        => LockedAsync(async () =>
        {
            var output = await ShellAsync(ct, "wm size").ConfigureAwait(false);
            var matches = Regex.Matches(output, @"(?m)^\s*(?:Physical|Override) size:\s*(\d+)x(\d+)\s*$");
            if (matches.Count == 0 ||
                !int.TryParse(matches[^1].Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int width) ||
                !int.TryParse(matches[^1].Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int height) ||
                width <= 0 || height <= 0)
                throw new AdbException("Cannot determine configured display size.");
            return (width, height);
        }, ct);

    /// <summary>Checks whether this serial is currently online.</summary>
    public Task<bool> IsOnlineAsync(CancellationToken ct = default)
        => LockedAsync(async () =>
        {
            var result = AdbTransport.Decode(await _transport.ExecuteAsync(["devices"], ct).ConfigureAwait(false));
            return result.Split('\n').Any(line => line.TrimEnd('\r') == Serial + "\tdevice");
        }, ct);

    /// <summary>Finds exactly one enabled element and taps its current bounds without interleaving driver operations.</summary>
    public Task TapAsync(By by, CancellationToken ct = default)
        => LockedAsync(async () =>
        {
            var matches = new UiHierarchy(await DumpAsync(ct).ConfigureAwait(false)).FindAll(by);
            if (matches.Count != 1 || !matches[0].Enabled)
                throw new InvalidOperationException("Expected exactly one enabled matching element.");
            var bounds = matches[0].Bounds;
            return await ShellAsync(ct, FormattableString.Invariant($"input tap {bounds.CenterX} {bounds.CenterY}")).ConfigureAwait(false);
        }, ct);

    public Task PressBackAsync(CancellationToken ct = default) => KeyAsync(4, ct);
    public Task HomeAsync(CancellationToken ct = default) => KeyAsync(3, ct);

    private Task KeyAsync(int code, CancellationToken ct)
        => LockedAsync(() => ShellAsync(ct, FormattableString.Invariant($"input keyevent {code}")), ct);

    public Task OpenLinkAsync(Uri uri, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new ArgumentException("Only absolute HTTP(S) links are supported.", nameof(uri));
        return LockedAsync(async () =>
        {
            var result = await ShellAsync(ct, "am start -W -a android.intent.action.VIEW -d " + Quote(uri.AbsoluteUri)).ConfigureAwait(false);
            if (result.Contains("Error:", StringComparison.OrdinalIgnoreCase))
                throw new AdbException(result);
            return result;
        }, ct);
    }

    public Task<byte[]> ScreenshotAsync(CancellationToken ct = default)
        => LockedAsync(async () =>
        {
            var bytes = await RunAsync(ct, "exec-out", "screencap", "-p").ConfigureAwait(false);
            byte[] magic = [137, 80, 78, 71, 13, 10, 26, 10];
            if (!bytes.AsSpan().StartsWith(magic))
                throw new AdbException("Screenshot is not a valid PNG stream.");
            return bytes;
        }, ct);

    private static void ValidatePoint(int x, int y)
    {
        if (x < 0 || y < 0) throw new ArgumentOutOfRangeException(nameof(x), "Coordinates must be nonnegative.");
    }
}
