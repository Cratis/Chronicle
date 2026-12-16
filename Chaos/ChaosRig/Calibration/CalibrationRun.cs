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
/// <param name="output">The run output directory.</param>
internal sealed class CalibrationRun(CalibrationOptions options, TwoKernelDockerEnvironment topology, CalibrationCohort cohort, IEventStore store, string output)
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
        using var cohort = new CalibrationCohort(options.CohortSize, topology.Connection, storeName, new SideLedger(ledger, runId), Path.Combine(output, "clients"));
        var run = new CalibrationRun(options, topology, cohort, store, output);
        try
        {
            var samples = await run.CollectDuring(new Ledger(ledger, runId), lifetime);
            await CalibrationOutput.Save(output, runId, options, run._timeline, samples, cancellation);
        }
        finally
        {
            // The kernels' own logs explain what the timeline only measures; capture them before teardown.
            await topology.CaptureKernelLogs(output, CancellationToken.None);
        }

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

    async Task<IReadOnlyList<CalibrationSample>> CollectDuring(Ledger ledger, CancellationTokenSource lifetime)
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

    Task WaitForActive(string phase, IPEndPoint? endpoint, CancellationToken deadline, CancellationToken cancellation) =>
        cohort.WaitForActive(
            endpoint,
            snapshot => cancellation.IsCancellationRequested ? Task.CompletedTask : CalibrationOutput.SaveDiagnostics(output, phase, snapshot, cancellation),
            deadline);

    Task Mark(string phase, CancellationToken deadline, CancellationToken cancellation) =>
        cohort.Mark(
            store,
            async (appended, handled) =>
            {
                if (cancellation.IsCancellationRequested) return;

                // The phase deadline has expired; read the cohort on its own short budget so the evidence is complete.
                using var read = Deadline(TimeSpan.FromSeconds(15), cancellation);
                var diagnostics = CalibrationMarkerDiagnostics.From(appended, handled, await cohort.Snapshot(read.Token));
                await CalibrationOutput.SaveMarkerDiagnostics(output, phase, diagnostics, cancellation);
            },
            deadline);

    async Task Measure(CancellationToken cancellation)
    {
        const string phase = "registration-wave";
        using var waveBudget = Deadline(options.Deadline, cancellation);
        var waveReached = await _timeline.Observe(
            phase,
            async token =>
            {
                await cohort.Register(token);
                await WaitForActive(phase, null, token, cancellation);
            },
            waveBudget.Token,
            cancellation);
        using var markerBudget = Deadline(options.Deadline, cancellation);
        if (!waveReached) await markerBudget.CancelAsync();
        var markerReached = await _timeline.Observe("initial-marker", token => Mark("initial-marker", token, cancellation), markerBudget.Token, cancellation);
        await _timeline.Observe("steady", token => Task.Delay(options.Duration, token), cancellation, cancellation);

        if (options.Scenario == "healthy") return;
        if (markerReached) await MeasureOneSilo(cancellation);
    }

    async Task MeasureOneSilo(CancellationToken cancellation)
    {
        var first = new IPEndPoint(topology.First.Address, DockerClusterKernel.SiloPort);
        var survivor = new IPEndPoint(topology.Second.Address, DockerClusterKernel.SiloPort);
        await _timeline.ReadLifecycle(topology, "before-stop", cancellation);
        await CalibrationOutput.SaveDiagnostics(output, "before-stop", await cohort.Snapshot(cancellation), cancellation);
        const string survivorPhase = "survivor-registration";
        using var failover = Deadline(options.Deadline, cancellation);
        var stopped = false;
        await _timeline.Observe(
            survivorPhase,
            async token =>
            {
                stopped = await _timeline.Observe("stop", topology.First.Stop, token, cancellation);
                await _timeline.ReadLifecycle(topology, "after-stop", cancellation);
                token.ThrowIfCancellationRequested();
                await WaitForActive(survivorPhase, survivor, token, cancellation);
            },
            failover.Token,
            cancellation);
        using var survivorMarker = Deadline(options.Deadline, cancellation);
        await _timeline.Observe("survivor-marker", token => Mark("survivor-marker", token, cancellation), survivorMarker.Token, cancellation);
        if (!stopped) return;

        await _timeline.ReadLifecycle(topology, "before-restart", cancellation);
        const string recoveryPhase = "recovery";
        using var recovery = Deadline(options.Deadline, cancellation);
        await _timeline.Observe(
            recoveryPhase,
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

                await WaitForActive(recoveryPhase, null, token, cancellation);
            },
            recovery.Token,
            cancellation);
        using var recoveryMarker = Deadline(options.Deadline, cancellation);
        await _timeline.Observe("recovery-marker", token => Mark("recovery-marker", token, cancellation), recoveryMarker.Token, cancellation);
    }
}
