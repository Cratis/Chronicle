// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;

namespace Cratis.Chronicle.Chaos;

/// <summary>Owns a single process identity and reapplies the same shape after each lost session.</summary>
/// <param name="transport">The attempt factory.</param>
/// <param name="shape">The reusable wire workload.</param>
/// <param name="namespaces">The namespaces owned by this worker.</param>
/// <param name="generation">The worker process generation.</param>
/// <param name="connectionId">The worker's fixed connection ID.</param>
/// <param name="registrant">The worker's fixed projection registrant.</param>
/// <param name="clock">The clock for retry delays.</param>
internal sealed class ShapeClientWorker(
    IShapeTransport transport,
    ShapeContracts shape,
    IReadOnlyList<string> namespaces,
    Guid generation,
    string connectionId,
    string registrant,
    TimeProvider clock) : IRecoveryClient
{
    static readonly Guid _processGeneration = Guid.NewGuid();
    static readonly string _processConnection = Guid.NewGuid().ToString("D");

    readonly ShapeSession[] _waves = [.. namespaces.Select(name => shape.SessionFor(name, connectionId, registrant))];
    readonly ShapeMarkerContract _markers = new(shape);
    readonly ShapeSubscriber _subscriber = ShapeSubscriber.Answering();
    ShapeClientState _state = new(generation, connectionId, 0, 0, false);
    IShapeSession? _active;

    /// <summary>Reports each session state published by the worker loop.</summary>
    internal event Action<ShapeClientState>? StateChanged;

    /// <inheritdoc/>
    public IReadOnlyList<string> Namespaces { get; } = [.. namespaces];

    /// <inheritdoc/>
    public ShapeClientState State => Volatile.Read(ref _state);

    /// <inheritdoc/>
    public async Task<ShapeMarker?> AppendMarker(string @namespace, CancellationToken cancellation)
    {
        var session = Volatile.Read(ref _active);
        if (session is null) return null;
        var marker = new ShapeMarker(@namespace, Guid.NewGuid().ToString("D"));
        return await session.Append(_markers.Append(marker), cancellation) ? marker : null;
    }

    /// <inheritdoc/>
    public async Task<bool> ReadMarker(ShapeMarker marker, CancellationToken cancellation)
    {
        var session = Volatile.Read(ref _active);
        return session is not null && ShapeMarkerContract.Matches(await session.Read(_markers.Read(marker), cancellation), marker);
    }

    /// <summary>Creates the worker that owns this process's identity.</summary>
    /// <param name="connection">The development connection string for both kernels.</param>
    /// <param name="shape">The reusable wire workload.</param>
    /// <param name="namespaces">The namespaces owned by this worker.</param>
    /// <param name="registrant">The fixed projection registrant.</param>
    /// <returns>The contract worker for the current process.</returns>
    internal static ShapeClientWorker ForProcess(string connection, ShapeContracts shape, IReadOnlyList<string> namespaces, string registrant) =>
        new(new GrpcShapeTransport(connection), shape, namespaces, _processGeneration, _processConnection, registrant, TimeProvider.System);

    /// <summary>Runs the worker until shutdown or a definitive contract failure.</summary>
    /// <param name="cancellation">The worker process lifetime.</param>
    /// <returns>Completion of the client loop.</returns>
    internal async Task Run(CancellationToken cancellation)
    {
        for (var attempt = 0; !cancellation.IsCancellationRequested; attempt++)
        {
            await using var session = transport.Open(State.ConnectionId, attempt);
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            var applied = false;
            var registration = Apply(session, lifetime.Token);
            try
            {
                if (await Task.WhenAny(registration, session.Closed).WaitAsync(cancellation) == registration)
                {
                    await registration;
                    applied = !session.Closed.IsCompleted;
                    if (applied) Publish(session, State with { Applied = State.Applied + 1, Ready = true });
                }
                await session.Closed.WaitAsync(cancellation);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            finally
            {
                var state = State;
                Publish(null, state with { Ready = false, Lost = state.Lost + (applied && !cancellation.IsCancellationRequested ? 1 : 0) });
                await lifetime.CancelAsync();
                await registration.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            await Task.Delay(TimeSpan.FromSeconds(1), clock, cancellation).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    async Task Apply(IShapeSession session, CancellationToken cancellation)
    {
        await session.Connected.WaitAsync(cancellation);
        foreach (var shapeSession in _waves)
        {
            foreach (var wave in shapeSession.Waves)
            {
                cancellation.ThrowIfCancellationRequested();
                await session.Apply(wave, _subscriber, cancellation);
            }
        }
    }

    void Publish(IShapeSession? session, ShapeClientState state)
    {
        Volatile.Write(ref _active, session);
        Volatile.Write(ref _state, state);
        StateChanged?.Invoke(state);
    }
}
