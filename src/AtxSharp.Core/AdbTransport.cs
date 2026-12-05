using System.Diagnostics;
using System.Text;

namespace AtxSharp.Core;

public sealed class AdbException(string message) : Exception(message);

public interface IAdbTransport
{
    Task<byte[]> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default);
}

public sealed class AdbTransport : IAdbTransport
{
    private readonly string _executable;
    private readonly TimeSpan _timeout;

    public AdbTransport(string executable = "adb", TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        _executable = executable;
        _timeout = timeout ?? TimeSpan.FromSeconds(30);
        if (_timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
    }

    public async Task<byte[]> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_timeout);
        var start = new ProcessStartInfo(_executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new AdbException("ADB process could not start.");
        using var buffer = new MemoryStream();
        var stdout = process.StandardOutput.BaseStream.CopyToAsync(buffer, deadline.Token);
        var stderr = process.StandardError.ReadToEndAsync(deadline.Token);
        try
        {
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(deadline.Token)).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
            throw new TimeoutException("ADB command exceeded its deadline.");
        }
        if (process.ExitCode != 0)
            throw new AdbException($"ADB exited with code {process.ExitCode}: {await stderr.ConfigureAwait(false)}");
        return buffer.ToArray();
    }

    public static string Decode(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}

public sealed record DeviceInfo(string Serial, string State);

public sealed class DeviceManager(IAdbTransport transport)
{
    public async Task<IReadOnlyList<DeviceInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        var output = AdbTransport.Decode(await transport.ExecuteAsync(["devices"], cancellationToken).ConfigureAwait(false));
        return output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2)
            .Select(parts => new DeviceInfo(parts[0], parts[1]))
            .ToArray();
    }

    public AndroidDriver Open(string serial) => new(transport, serial);
}
