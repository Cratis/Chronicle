// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Driver;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Coordinates one measured scenario without deriving a pass/fail verdict.
/// </summary>
/// <param name="options">The validated options.</param>
/// <param name="topology">The started cluster.</param>
/// <param name="cohort">The observer cohort.</param>
/// <param name="store">The input stream and marker writer.</param>
internal sealed class CalibrationRun(CalibrationOptions options, TwoKernelDockerEnvironment topology, CalibrationCohort cohort, IEventStore store)
{
    readonly CalibrationTimeline _timeline = new();

    /// <summary>Runs calibration in a label-owned, disposable two-kernel environment.</summary>
    /// <param name="options">The validated options.</param>
    /// <param name="cancellation">The command lifetime token.</param>
    /// <returns>Zero after writing the measurement artifacts.</returns>
    internal static async Task<int> Run(CalibrationOptions options, CancellationToken cancellation)
    {
        var runId = Guid.NewGuid().ToString("N");
        var output = Path.Combine("Chaos", "runs", $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fffffff'Z'}-calibrate-{options.Scenario}");
        Directory.CreateDirectory(output);
        Console.WriteLine($"Calibration run: {runId}; output: {Path.GetFullPath(output)}");
        await using var topology = new TwoKernelDockerEnvironment(runId, "cratis/chronicle:local-development-slim", keep: false, options.MemoryLimitBytes, options.MemoryLimitBytes);
        await topology.Start(cancellation);

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        using var ledger = new MongoClient(topology.LedgerConnection);
        using var writer = CalibrationCohort.CreateClient(topology.Connection);
        var storeName = $"calibrate-{runId}";
        using var startup = Deadline(options.Deadline, cancellation);
        var store = await CalibrationCohort.Open(writer, storeName, startup.Token);
        using var cohort = new CalibrationCohort(options.CohortSize, topology.Connection, storeName, new SideLedger(ledger, runId));
        var run = new CalibrationRun(options, topology, cohort, store);
        var samples = await run.CollectDuring(new Ledger(ledger, runId), output, lifetime);
        await CalibrationOutput.Save(output, runId, options, run._timeline, samples, cancellation);
        return 0;
    }

    static async Task StopTasks(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            // Producer cancellation is expected; sampler flushes completed readings before returning.
        }
    }

    static async Task WaitForReady(DockerClusterKernel kernel, CancellationToken cancellation)
    {
        // WaitForReady bounds its own polling. Keep the caller's measurement deadline authoritative.
        while (true)
        {
            try
            {
                await kernel.WaitForReady(cancellation);
                return;
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
            }
        }
    }

    static CancellationTokenSource Deadline(TimeSpan budget, CancellationToken cancellation)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(budget);
        return deadline;
    }

    async Task<IReadOnlyList<CalibrationSample>> CollectDuring(Ledger ledger, string output, CancellationTokenSource lifetime)
    {
        var samples = new CalibrationSampler(topology, options.SampleInterval, _timeline);
        var sampling = samples.Collect(Path.Combine(output, "samples.jsonl"), lifetime.Token);
        var production = Producer.RunAtRate(store, ledger, options.EventsPerSecond, lifetime.Token);
        var scenario = Measure(lifetime.Token);
        try
        {
            // The steady input and sampler are essential; a background failure must not yield a baseline.
            await Task.WhenAny(scenario, production, sampling).Unwrap();
        }
        finally
        {
            await lifetime.CancelAsync();
            await StopTasks(production, sampling, scenario);
        }

        return await sampling;
    }

    async Task Measure(CancellationToken cancellation)
    {
        using var waveBudget = Deadline(options.Deadline, cancellation);
        var waveReached = await _timeline.Observe(
            "registration-wave",
            async token =>
            {
                await cohort.Register(token);
                await cohort.WaitForActive(null, token);
            },
            waveBudget.Token,
            cancellation);
        using var markerBudget = Deadline(options.Deadline, cancellation);
        if (!waveReached) await markerBudget.CancelAsync();
        var markerReached = await _timeline.Observe("initial-marker", token => cohort.Mark(store, token), markerBudget.Token, cancellation);
        await _timeline.Observe("steady", token => Task.Delay(options.Duration, token), cancellation, cancellation);

        if (options.Scenario == "healthy") return;
        if (markerReached) await MeasureOneSilo(cancellation);
    }

    async Task MeasureOneSilo(CancellationToken cancellation)
    {
        var first = new IPEndPoint(topology.First.Address, DockerClusterKernel.SiloPort);
        var survivor = new IPEndPoint(topology.Second.Address, DockerClusterKernel.SiloPort);
        await _timeline.ReadLifecycle(topology, "before-stop", cancellation);
        using var failover = Deadline(options.Deadline, cancellation);
        var stopped = false;
        var reRegistered = await _timeline.Observe(
            "survivor-registration",
            async token =>
            {
                stopped = await _timeline.Observe("stop", topology.First.Stop, token, cancellation);
                await _timeline.ReadLifecycle(topology, "after-stop", cancellation);
                token.ThrowIfCancellationRequested();
                await cohort.WaitForActive(survivor, token);
            },
            failover.Token,
            cancellation);
        if (!reRegistered) await failover.CancelAsync();
        await _timeline.Observe("survivor-marker", token => cohort.Mark(store, token), failover.Token, cancellation);
        if (!stopped) return;

        await _timeline.ReadLifecycle(topology, "before-restart", cancellation);
        using var recovery = Deadline(options.Deadline, cancellation);
        var recovered = await _timeline.Observe(
            "recovery",
            async token =>
            {
                await _timeline.Observe("restart", topology.First.Restart, token, cancellation);
                await _timeline.ReadLifecycle(topology, "after-restart", cancellation);
                token.ThrowIfCancellationRequested();
                await WaitForReady(topology.First, token);
                while (!ClusterMembership.IsOneCluster(topology.RunId, first, survivor, await topology.ReadActiveMembers(token)))
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250), token);
                }

                await cohort.WaitForActive(null, token);
            },
            recovery.Token,
            cancellation);
        if (!recovered) await recovery.CancelAsync();
        await _timeline.Observe("recovery-marker", token => cohort.Mark(store, token), recovery.Token, cancellation);
    }
}
