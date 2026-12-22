// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Coordinates a fault schedule and the final consistency verdict.
/// </summary>
internal static class ChaosRun
{
    static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    /// <summary>
    /// Executes a dedicated chaos run.
    /// </summary>
    /// <param name="options">The validated run options.</param>
    /// <param name="cancellation">The run cancellation token.</param>
    /// <returns>The verdict exit code.</returns>
    public static async Task<int> Run(RunOptions options, CancellationToken cancellation)
    {
        Directory.CreateDirectory(options.Output);
        var runId = Guid.NewGuid().ToString("N");
        var schedule = FaultSchedule.Create(options);
        Console.WriteLine($"Seed: {options.Seed}; run: {runId}; output: {Path.GetFullPath(options.Output)}");
        foreach (var item in schedule) Console.WriteLine($"PLAN {item.At.TotalSeconds:F1}s {item.Kind} resume={item.Resume}");
        await Save(options.Output, "options.json", options, cancellation);
        await Save(options.Output, "schedule.json", schedule, cancellation);
        try
        {
            return await Execute(options, runId, schedule, cancellation);
        }
        catch (Exception exception)
        {
            var failure = RunFailure.From(options.Seed, runId, exception, cancellation.IsCancellationRequested);
            return await RecordFailure(options.Output, failure);
        }
    }

    static async Task<int> RecordFailure(string output, RunFailure failure)
    {
        await Console.Error.WriteLineAsync($"COULD NOT RUN ({failure.Status}): {failure.Reason}");
        using var diagnostic = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await Save(output, "failure.json", failure, diagnostic.Token).WaitAsync(diagnostic.Token);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Could not persist failure.json: {exception.Message}");
        }
        return failure.ExitCode;
    }

    static async Task<int> Execute(RunOptions options, string runId, IReadOnlyList<ScheduledFault> schedule, CancellationToken cancellation)
    {
        await using var environment = new DockerEnvironment(runId, options.KeepContainers);
        try
        {
            return await Workload(options, environment, schedule, cancellation);
        }
        finally
        {
            using var logs = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await DockerEnvironment.CaptureLogsFor("containers", () => environment.CaptureLogs(options.Output, logs.Token).WaitAsync(logs.Token));
            if (options.KeepContainers) Console.WriteLine($"Containers retained. Cleanup: dotnet run --project Chaos/ChaosRig -- cleanup --run-id {runId}");
        }
    }

    static async Task<int> Workload(RunOptions options, DockerEnvironment environment, IReadOnlyList<ScheduledFault> schedule, CancellationToken cancellation)
    {
        var storeName = $"chaos-{environment.RunId}";
        await using var consumer = new ChildWorker("consumer", environment, storeName, options.Output);
        await using var producer = new ChildWorker("producer", environment, storeName, options.Output);
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        startup.CancelAfter(TimeSpan.FromMinutes(3));
        await environment.Start(startup.Token).WaitAsync(startup.Token);
        await consumer.Start(startup.Token);
        await producer.Start(startup.Token);
        var clock = Stopwatch.StartNew();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(RunTiming.Remaining(options.Duration, options.Settle, clock.Elapsed));
        Console.WriteLine($"DEADLINE workload={options.Duration + options.Settle} (duration + settle)");
        var executor = new FaultExecutor(environment, producer, consumer);
        await executor.Run(schedule, options.Duration, deadline.Token);
        await executor.Recover(deadline.Token);
        var remaining = RunTiming.ForObservation(options, clock.Elapsed);
        return await Observe(remaining, environment, (producer, consumer), executor.KernelExits, cancellation);
    }

    static async Task<int> Observe(RunOptions options, DockerEnvironment environment, (ChildWorker Producer, ChildWorker Consumer) workers, IReadOnlyList<KernelExit> exits, CancellationToken cancellation)
    {
        var clock = Stopwatch.StartNew();
        var (producer, consumer) = workers;

        // Killing fences even an append whose transport timed out. Its prewritten intention remains unknown/intended.
        await producer.Kill();
        if (!consumer.IsRunning) throw new InvalidOperationException("Consumer exited outside a scheduled fault.");
        using var ledgerClient = new MongoClient(environment.LedgerConnection);
        var sideLedger = new SideLedger(ledgerClient, environment.RunId);
        await using var lifetime = new BoundedHost(environment.Connection, $"chaos-{environment.RunId}", sideLedger);
        var host = lifetime.Host;
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        startup.CancelAfter(RunTiming.Remaining(TimeSpan.Zero, options.Settle, clock.Elapsed));
        try
        {
            await host.StartAsync(startup.Token).WaitAsync(startup.Token);
            var store = await host.Services.GetRequiredService<IChronicleClient>().GetEventStore($"chaos-{environment.RunId}").WaitAsync(TimeSpan.FromSeconds(60), startup.Token);

            // Local metadata is needed for native model reads; the reader must not register or run consumers.
            await store.DiscoverAll().WaitAsync(TimeSpan.FromSeconds(60), startup.Token);
            var reader = new Reader(store, new Ledger(ledgerClient, environment.RunId), sideLedger, new(environment.MongoConnection));
            var budget = RunTiming.Remaining(TimeSpan.Zero, options.Settle, clock.Elapsed);

            // Sample expiry ends the drain, but only caller cancellation may discard a complete snapshot.
            var snapshot = await Settle(reader, budget, options.Output, cancellation);
            return await Finish(snapshot with { KernelExits = exits }, options, environment.RunId, cancellation);
        }
        finally
        {
            using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await host.StopAsync(shutdown.Token).WaitAsync(shutdown.Token);
        }
    }

    static async Task<VerdictInput> Settle(Reader reader, TimeSpan budget, string output, CancellationToken cancellation)
    {
        var cutoff = DateTimeOffset.UtcNow + budget;
        var clock = Stopwatch.StartNew();
        VerdictInput? latest = null;
        Exception? lastError = null;
        var stability = new DrainStability();
        while (clock.Elapsed < budget)
        {
            using var sample = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            sample.CancelAfter(budget - clock.Elapsed);
            try
            {
                latest = await reader.Collect(sample.Token).WaitAsync(sample.Token);

                // Require unchanged durable progress, not unchanged delivery counters.
                var observedAt = DateTimeOffset.UtcNow;
                if (latest.RecoveryDeadlines.Any(deadline => deadline.EligibleAt > observedAt)) stability.Reset();
                else if (stability.Observe(latest)) return latest;
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                lastError = exception;
                stability.Reset();
                await File.AppendAllTextAsync(Path.Combine(output, "settle-errors.log"), $"{exception}\n", cancellation);
            }
            var remaining = budget - clock.Elapsed;
            if (remaining > TimeSpan.Zero) await Task.Delay(remaining < TimeSpan.FromSeconds(1) ? remaining : TimeSpan.FromSeconds(1), cancellation);
        }
        cancellation.ThrowIfCancellationRequested();
        if (latest is null) throw new InvalidOperationException("Could not collect a complete snapshot before the settle deadline.", lastError);

        return latest with { Settled = false, SettleCutoff = cutoff };
    }

    static async Task<int> Finish(VerdictInput snapshot, RunOptions options, string runId, CancellationToken cancellation)
    {
        await Save(options.Output, "snapshot.json", snapshot, cancellation);
        if (options.SelfTestViolation)
        {
            var acknowledged = snapshot.Ledger.FirstOrDefault(entry => entry.Status == "acked" && snapshot.Events.Any(item => item.Id == entry.Id))
                ?? throw new InvalidOperationException("Self-test requires an acknowledged event present in the snapshot.");
            snapshot = snapshot with { Events = snapshot.Events.Where(item => item.Id != acknowledged.Id).ToArray() };
            await Save(options.Output, "self-test-snapshot.json", snapshot, cancellation);
        }
        var verdict = Verdict.Compare(snapshot);
        await Save(options.Output, "verdict.json", verdict, cancellation);
        foreach (var violation in verdict.Violations) Console.WriteLine($"VIOLATION: {violation}");
        foreach (var observation in verdict.UnresolvedLiveness) Console.WriteLine($"UNRESOLVED: {observation}");
        if (verdict.ExpectedFencingRecoveries != 0) Console.WriteLine($"INFO: Expected single-writer fencing; kernel restored {verdict.ExpectedFencingRecoveries} time(s).");
        Console.WriteLine(VerdictFormatter.Format(verdict, options.Seed, snapshot.Events.Count, snapshot.Observers.Count));
        if (verdict.ExitCode == 2)
        {
            return await RecordFailure(options.Output, new(options.Seed, runId, "inconclusive", verdict.InconclusiveReason));
        }
        return verdict.ExitCode;
    }

    static Task Save<T>(string directory, string file, T value, CancellationToken cancellation) => File.WriteAllTextAsync(Path.Combine(directory, file), JsonSerializer.Serialize(value, _json), cancellation);
}
