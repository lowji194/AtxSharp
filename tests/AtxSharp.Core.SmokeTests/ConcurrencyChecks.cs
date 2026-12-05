using AtxSharp.Core;

internal static class ConcurrencyChecks
{
    private static TaskCompletionSource<bool> Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    public static async Task RunAsync(Action<bool, string> check)
    {
        var manager = new DeviceManager(new NoopTransport(), 2);
        var drivers = await Task.WhenAll(Enumerable.Range(0, 50)
            .Select(_ => Task.Run(() => manager.Open("A"))));
        check(drivers.All(driver => ReferenceEquals(driver, drivers[0])), "Concurrent Open reuses one driver per serial");
        check(!ReferenceEquals(manager.Open("A"), manager.Open("B")), "Distinct serials have distinct drivers");

        var aStarted = Signal();
        var bStarted = Signal();
        var release = Signal();
        var secondA = Signal();
        var cStarted = Signal();
        var a = manager.RunExclusiveAsync("A", async (_, ct) =>
        {
            aStarted.TrySetResult(true);
            await release.Task.WaitAsync(ct);
        });
        await aStarted.Task.WaitAsync(Deadline);
        var a2 = manager.RunExclusiveAsync("A", (_, _) =>
        {
            secondA.TrySetResult(true);
            return Task.CompletedTask;
        });
        var b = manager.RunExclusiveAsync("B", async (_, ct) =>
        {
            bStarted.TrySetResult(true);
            await release.Task.WaitAsync(ct);
        });
        await bStarted.Task.WaitAsync(Deadline);
        check(!secondA.Task.IsCompleted, "Same-device workflows cannot overlap");
        var c = manager.RunExclusiveAsync("C", (_, _) =>
        {
            cStarted.TrySetResult(true);
            return Task.CompletedTask;
        });
        check(!cStarted.Task.IsCompleted, "Global concurrency limit enforced");
        check(aStarted.Task.IsCompleted && bStarted.Task.IsCompleted, "Different devices run concurrently");

        using (var cancelled = new CancellationTokenSource())
        {
            var waiting = manager.RunExclusiveAsync("A", (_, _) => Task.CompletedTask, cancelled.Token);
            cancelled.Cancel();
            try { await waiting.WaitAsync(Deadline); check(false, "Queued cancellation"); }
            catch (OperationCanceledException) { check(true, "Queued cancellation"); }
        }
        release.TrySetResult(true);
        await Task.WhenAll(a, a2, b, c).WaitAsync(Deadline);
        check(secondA.Task.IsCompleted && cStarted.Task.IsCompleted, "Queued workflows resume");

        try
        {
            await manager.RunExclusiveAsync("A", (_, _) => Task.FromException(new InvalidOperationException("test")));
            check(false, "Failure propagation");
        }
        catch (InvalidOperationException) { check(true, "Failure propagation"); }
        await manager.RunExclusiveAsync("A", (_, _) => Task.CompletedTask).WaitAsync(Deadline);
        check(true, "Workflow locks released after error");

        var outcomes = await manager.RunBatchAsync(["A","B","A"], (driver, _) =>
            driver.Serial == "A" ? Task.FromException(new InvalidOperationException("test")) : Task.CompletedTask);
        check(outcomes.Count == 2 && !outcomes[0].Succeeded && outcomes[1].Succeeded, "Batch deduplication and failure isolation");

        try
        {
            await manager.RunExclusiveAsync("A", (_, ct) => manager.RunExclusiveAsync("A", (_, _) => Task.CompletedTask, ct)).WaitAsync(Deadline);
            check(false, "Nested workflow rejected");
        }
        catch (InvalidOperationException) { check(true, "Nested workflow rejected"); }

        var single = new DeviceManager(new NoopTransport(), 1);
        var hold = Signal();
        var started = Signal();
        var first = single.RunExclusiveAsync("A", async (_, ct) => { started.TrySetResult(true); await hold.Task.WaitAsync(ct); });
        await started.Task.WaitAsync(Deadline);
        using (var cancelled = new CancellationTokenSource())
        {
            var waiting = single.RunExclusiveAsync("B", (_, _) => Task.CompletedTask, cancelled.Token);
            cancelled.Cancel();
            try { await waiting.WaitAsync(Deadline); check(false, "Capacity cancellation"); }
            catch (OperationCanceledException) { check(true, "Capacity cancellation"); }
        }
        hold.TrySetResult(true);
        await first.WaitAsync(Deadline);
        await single.RunExclusiveAsync("B", (_, _) => Task.CompletedTask).WaitAsync(Deadline);
        check(true, "Device gate released after capacity cancellation");
    }

    private sealed class NoopTransport : IAdbTransport
    {
        public Task<byte[]> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
            => Task.FromResult(Array.Empty<byte>());
    }
}
