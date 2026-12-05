using System.Collections.Concurrent;

namespace AtxSharp.Core;

/// <summary>Outcome of an independent device workflow. Cancellation is propagated to the caller.</summary>
public sealed record DeviceWorkflowResult(string Serial, Exception? Error)
{
    public bool Succeeded => Error is null;
}

/// <summary>
/// Owns one driver and one workflow gate per serial. Share a manager across workers.
/// Workflow exclusivity applies to cooperating callers using RunExclusiveAsync or RunBatchAsync.
/// </summary>
public sealed class DeviceManager
{
    private sealed class Entry(IAdbTransport transport, string serial)
    {
        public AndroidDriver Driver { get; } = new(transport, serial);
        public SemaphoreSlim WorkflowGate { get; } = new(1, 1);
    }

    private readonly IAdbTransport _transport;
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _capacity;
    private readonly AsyncLocal<bool> _insideWorkflow = new();

    public int MaxConcurrentWorkflows { get; }

    public DeviceManager(IAdbTransport transport) : this(transport, 8) { }

    public DeviceManager(IAdbTransport transport, int maxConcurrentWorkflows)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrentWorkflows, 1);
        _transport = transport;
        MaxConcurrentWorkflows = maxConcurrentWorkflows;
        _capacity = new(maxConcurrentWorkflows, maxConcurrentWorkflows);
    }

    private Entry GetEntry(string serial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        return _entries.GetOrAdd(serial, key => new Entry(_transport, key));
    }

    public AndroidDriver Open(string serial) => GetEntry(serial).Driver;

    public async Task<IReadOnlyList<DeviceInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        var output = AdbTransport.Decode(await _transport.ExecuteAsync(["devices"], cancellationToken).ConfigureAwait(false));
        return output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2)
            .Select(parts => new DeviceInfo(parts[0], parts[1]))
            .ToArray();
    }

    /// <summary>
    /// Runs one complete workflow per serial at a time with a global concurrency limit.
    /// Await all device operations inside the callback. Do not call manager workflows recursively
    /// or issue unmanaged driver commands concurrently with these workflows.
    /// </summary>
    public async Task<T> RunExclusiveAsync<T>(string serial,
        Func<AndroidDriver, CancellationToken, Task<T>> workflow, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        if (_insideWorkflow.Value) throw new InvalidOperationException("Nested workflows on the same manager are not supported.");
        var entry = GetEntry(serial);
        await entry.WorkflowGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await _capacity.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                _insideWorkflow.Value = true;
                ct.ThrowIfCancellationRequested();
                return await workflow(entry.Driver, ct).ConfigureAwait(false);
            }
            finally
            {
                _insideWorkflow.Value = false;
                _capacity.Release();
            }
        }
        finally { entry.WorkflowGate.Release(); }
    }

    public async Task RunExclusiveAsync(string serial,
        Func<AndroidDriver, CancellationToken, Task> workflow, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        await RunExclusiveAsync<bool>(serial, async (driver, token) =>
        {
            await workflow(driver, token).ConfigureAwait(false);
            return true;
        }, ct).ConfigureAwait(false);
    }

    /// <summary>Runs one workflow per distinct serial. A device failure does not stop other devices.</summary>
    public async Task<IReadOnlyList<DeviceWorkflowResult>> RunBatchAsync(IEnumerable<string> serials,
        Func<AndroidDriver, CancellationToken, Task> workflow, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(workflow);
        if (_insideWorkflow.Value) throw new InvalidOperationException("Nested workflows on the same manager are not supported.");
        ct.ThrowIfCancellationRequested();
        var keys = serials.Distinct(StringComparer.Ordinal).ToArray();
        foreach (var key in keys) ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return await Task.WhenAll(keys.Select(async serial =>
        {
            try
            {
                await RunExclusiveAsync(serial, workflow, ct).ConfigureAwait(false);
                return new DeviceWorkflowResult(serial, null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { return new DeviceWorkflowResult(serial, ex); }
        })).ConfigureAwait(false);
    }
}
