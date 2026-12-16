// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Runs selected cases in separate Docker environments and records their verdicts.
/// </summary>
internal static class RecoveryRun
{
    const string KernelImage = "cratis/chronicle:local-development-slim";
    static readonly JsonSerializerOptions _json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter<RecoveryStatus>() } };

    /// <summary>
    /// Runs the selection serially and persists evidence even when a case is canceled or incomplete.
    /// </summary>
    /// <param name="options">The validated options.</param>
    /// <param name="cancellation">Caller cancellation.</param>
    /// <returns>The aggregate exit code.</returns>
    internal static async Task<int> Run(RecoveryOptions options, CancellationToken cancellation)
    {
        Directory.CreateDirectory(options.Output);
        var cases = new Dictionary<string, RecoveryResult>(StringComparer.Ordinal);
        foreach (var name in options.Cases)
        {
            var verdict = await RunCase(name, options, cancellation);
            cases.Add(name, verdict);
            await Save(options.Output, $"recovery-{name}.json", verdict);
            Console.WriteLine($"{name}: {verdict.Status} — {verdict.Reason}");
        }
        var summary = new RecoverySummary(cases);
        await Save(options.Output, "recovery-summary.json", summary);
        Console.WriteLine($"Recovery exit code: {summary.ExitCode}; summary: {Path.Combine(options.Output, "recovery-summary.json")}");
        return summary.ExitCode;
    }

    static async Task<RecoveryResult> RunCase(string name, RecoveryOptions options, CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(options.CaseDeadline);
        RecoveryResult? verdict = null;
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            var runId = Guid.NewGuid().ToString("N");
            Console.WriteLine($"Recovery case: {name}; run: {runId}; deadline: {options.CaseDeadline}");
            await using var environment = new TwoKernelDockerEnvironment(runId, KernelImage, keep: false, options.MemoryLimitBytes);
            await environment.Start(deadline.Token);
            await using var clients = new ShapeWorkerCohort(environment.Connection);
            var rig = new RecoveryRig(new DockerRecoveryTopology(environment), clients.Start, TimeProvider.System, options.CaseDeadline);
            verdict = await Score(rig, name, deadline.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return new(RecoveryStatus.Incomplete, "The recovery run was canceled.");
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return new(RecoveryStatus.Incomplete, "The recovery case deadline expired.");
        }
        catch (Exception exception)
        {
            if (verdict is { Status: RecoveryStatus.Violation })
            {
                return verdict with { Reason = $"{verdict.Reason} Cleanup failed: {exception.Message}" };
            }
            return new(RecoveryStatus.Incomplete, $"Recovery infrastructure failed: {exception.Message}", verdict?.SiloDeclaredDead);
        }
        return verdict;
    }

    static Task<RecoveryResult> Score(RecoveryRig rig, string name, CancellationToken cancellation) => name switch
    {
        "reconnect" => rig.Reconnect(cancellation),
        "memory" => rig.Memory(cancellation),
        "rolling" => rig.RollingRestart(cancellation),
        _ => throw new InvalidRecoveryInvocation($"Unknown recovery case: {name}.")
    };

    static async Task Save<T>(string directory, string fileName, T value)
    {
        await using var stream = File.Create(Path.Combine(directory, fileName));
        await JsonSerializer.SerializeAsync(stream, value, _json);
    }
}
