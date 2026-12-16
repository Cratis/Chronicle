// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Runs a contract client in an isolated child process. Standard output carries only worker messages.
/// </summary>
internal static class ShapeWorkerCommand
{
    /// <summary>The internal command used by the recovery driver.</summary>
    internal const string Verb = "shape-worker";

    /// <summary>
    /// Starts the session loop and serves marker requests from the parent until either loop ends.
    /// </summary>
    /// <param name="args">The two-kernel connection and assigned namespace.</param>
    /// <param name="cancellation">The process lifetime.</param>
    /// <returns>The command exit code.</returns>
    /// <exception cref="InvalidRecoveryInvocation">The connection or namespace argument is missing.</exception>
    internal static async Task<int> Run(string[] args, CancellationToken cancellation)
    {
        if (args.Length != 2) throw new InvalidRecoveryInvocation("The recovery worker requires a connection and namespace.");
        var worker = ShapeClientWorker.ForProcess(args[0], CreateShape(), [args[1]], "chaos-recovery");
        worker.StateChanged += state => Publish(new(state));
        Publish(new(worker.State));
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        try
        {
            await Task.WhenAny(worker.Run(lifetime.Token), Serve(worker, lifetime.Token)).Unwrap();
            return 0;
        }
        finally
        {
            await lifetime.CancelAsync();
        }
    }

    /// <summary>
    /// Uses the tenth-profile definitions with a small two-namespace cohort.
    /// </summary>
    /// <returns>The recovery workload shared by the driver and child processes.</returns>
    internal static ShapeContracts CreateShape() => ShapeContracts.Create(
        ShapeCatalog.Generate(ShapeProfiles.Load(ShapeProfiles.Tenth) with { Namespaces = 2 }), "chaos-recovery", WellKnownSinkTypes.MongoDB);

    static async Task Serve(ShapeClientWorker worker, CancellationToken cancellation)
    {
        using var input = new StreamReader(Console.OpenStandardInput());
        while (await input.ReadLineAsync(cancellation) is { } line)
        {
            var request = JsonSerializer.Deserialize<ShapeWorkerRequest>(line)
                ?? throw new RecoveryWorkerFailed("The recovery driver sent an empty worker request.");
            Publish(new(null, request.Id, await HandleMarker(worker, request, cancellation)));
        }
    }

    static async Task<ShapeMarker?> HandleMarker(ShapeClientWorker worker, ShapeWorkerRequest request, CancellationToken cancellation)
    {
        if (request.Marker is null) return await worker.AppendMarker(request.Namespace, cancellation);
        return await worker.ReadMarker(request.Marker, cancellation) ? request.Marker : null;
    }

    static void Publish(ShapeWorkerMessage message) => Console.WriteLine(JsonSerializer.Serialize(message));
}
