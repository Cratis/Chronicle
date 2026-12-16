// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.EventSequences;
using Grpc.Core;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Owns one independently connected client and reactor per application. All observe the same event log.
/// </summary>
internal sealed class CalibrationCohort : IDisposable
{
    readonly List<ChronicleClient> _clients = [];
    readonly IEventStore?[] _stores;
    readonly ChaosReactor _reactor;
    readonly string _connection;
    readonly string _storeName;
    readonly Lock _markerLock = new();
    (string Id, TaskCompletionSource[] Deliveries)? _marker;

    /// <summary>Initializes a new instance of the <see cref="CalibrationCohort"/> class.</summary>
    /// <param name="size">The number of independent clients.</param>
    /// <param name="connection">The two-kernel connection string.</param>
    /// <param name="storeName">The shared, run-specific store.</param>
    /// <param name="sideLedger">The Chaos reactor delivery ledger.</param>
    internal CalibrationCohort(int size, string connection, string storeName, SideLedger sideLedger)
    {
        _stores = new IEventStore?[size];
        _connection = connection;
        _storeName = storeName;
        _reactor = new(sideLedger);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var client in _clients) client.Dispose();
    }

    /// <summary>Creates a producer client with keep-alive and no automatic observer registrations.</summary>
    /// <param name="connection">The two-kernel connection string.</param>
    /// <returns>The caller-owned client.</returns>
    internal static ChronicleClient CreateClient(string connection)
    {
        var options = ChronicleOptions.FromConnectionString(connection);
        options.RegistrationMode = RegistrationMode.EventTypesOnly;
        return new(options, new DefaultClientArtifactsProvider(new ChaosDiscovery("producer")));
    }

    /// <summary>Opens a store and ensures the workload event type is registered.</summary>
    /// <param name="client">The client opening the store.</param>
    /// <param name="storeName">The shared, run-specific store.</param>
    /// <param name="cancellation">The registration deadline.</param>
    /// <returns>The registered store.</returns>
    /// <exception cref="InvalidOperationException">Registration did not succeed.</exception>
    internal static async Task<IEventStore> Open(ChronicleClient client, string storeName, CancellationToken cancellation)
    {
        var store = await client.GetEventStore(storeName).WaitAsync(cancellation);
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            var registration = store.Registration;
            if (registration.HasRun && !registration.IsRegistering)
            {
                if (!registration.IsSuccess) throw new InvalidOperationException("Calibration event type registration did not succeed.");
                return store;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellation);
        }
    }

    /// <summary>Starts the full registration wave without serializing registration across cohort members.</summary>
    /// <param name="cancellation">The registration deadline.</param>
    /// <returns>The registration task.</returns>
    internal Task Register(CancellationToken cancellation)
    {
        for (var index = 0; index < _stores.Length; index++) _clients.Add(CreateClient(_connection));
        return Task.WhenAll(Enumerable.Range(0, _stores.Length).Select(index => Register(index, cancellation)));
    }

    /// <summary>Waits for every reactor to be active on its application's current session.</summary>
    /// <param name="endpoint">When supplied, every reactor must be registered on this silo.</param>
    /// <param name="cancellation">The observation deadline.</param>
    /// <returns>The observation task.</returns>
    internal async Task WaitForActive(IPEndPoint? endpoint, CancellationToken cancellation)
    {
        while (true)
        {
            var active = await Task.WhenAll(Enumerable.Range(0, _stores.Length).Select(index => IsActive(index, endpoint, cancellation)));
            if (active.All(value => value)) return;
            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation);
        }
    }

    /// <summary>Appends one marker and waits for every reactor to finish its Chaos handler for that exact event.</summary>
    /// <param name="producer">The store used to append the marker.</param>
    /// <param name="cancellation">The marker observation deadline.</param>
    /// <returns>The completion task.</returns>
    /// <exception cref="InvalidOperationException">The marker append was refused.</exception>
    internal async Task Mark(IEventStore producer, CancellationToken cancellation)
    {
        var id = Guid.NewGuid().ToString("N");
        var markerEvent = new ChaosEvent(id, DateTimeOffset.UtcNow, 1);
        var deliveries = Enumerable.Range(0, _stores.Length).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        lock (_markerLock) _marker = (id, deliveries);
        try
        {
            // The normal input can be backlogged on its own event sources. The marker is a separate partition.
            while (true)
            {
                try
                {
                    var append = await producer.EventLog.AppendOnce(id, markerEvent, new IdempotencyKey(id)).WaitAsync(cancellation);

                    // A lost acknowledgement can leave this same marker in the log; require its deliveries either way.
                    if (!append.IsSuccess && !append.HasIdempotencyConflicts) throw new InvalidOperationException("Calibration marker append was refused.");
                    break;
                }
                catch (RpcException exception) when (IsTransient(exception))
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation);
                }
            }

            await Task.WhenAll(deliveries.Select(delivery => delivery.Task)).WaitAsync(cancellation);
        }
        finally
        {
            lock (_markerLock) _marker = null;
        }
    }

    static string ObserverId(int index) => $"{ChaosReactor.Identifier}-{index}";

    static bool IsTransient(RpcException exception) => exception.StatusCode is StatusCode.Unavailable or StatusCode.Cancelled or StatusCode.DeadlineExceeded;

    static bool IsCurrentSession(IConnectionLifecycle lifecycle, ConnectionId session) => lifecycle.IsConnected && lifecycle.ConnectionId == session;

    static bool MatchesSilo(string address, IPEndPoint? endpoint) => endpoint is null || address.StartsWith($"{endpoint}@", StringComparison.Ordinal);

    async Task Register(int index, CancellationToken cancellation)
    {
        var store = await Open(_clients[index], _storeName, cancellation);
        await store.Reactors.Register(ObserverId(index), builder => builder.On<ChaosEvent>(async (@event, context) =>
        {
            await _reactor.On(@event, context);
            lock (_markerLock)
            {
                if (_marker is { } marker && marker.Id == @event.LedgerId) marker.Deliveries[index].TrySetResult();
            }
        })).WaitAsync(cancellation);
        _stores[index] = store;
    }

    async Task<bool> IsActive(int index, IPEndPoint? endpoint, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (_stores[index] is not { } store) return false;
        var lifecycle = store.Connection.Lifecycle;
        if (!lifecycle.IsConnected) return false;
        var session = lifecycle.ConnectionId;
        try
        {
            var observers = (await ((IGetServicesAsynchronously)store.Connection).GetServices(cancellation)).Observers;
            var observer = await observers.GetObserverInformation(
                new() { EventStore = store.Name, Namespace = store.Namespace, EventSequenceId = EventSequenceId.Log, ObserverId = ObserverId(index) },
                cancellation);
            if (observer is not { IsSubscribed: true, RunningState: ObserverRunningState.Active }) return false;
            var clients = await observers.GetConnectedClientsForObserver(
                new() { EventStore = store.Name, Namespace = store.Namespace, EventSequenceId = EventSequenceId.Log, ObserverId = ObserverId(index) },
                cancellation);
            return IsCurrentSession(lifecycle, session) && clients.Any(client => client.ConnectionId == session.Value && MatchesSilo(client.SiloAddress, endpoint));
        }
        catch (RpcException exception) when (IsTransient(exception))
        {
            return false;
        }
        catch (ObjectDisposedException) when (!IsCurrentSession(lifecycle, session))
        {
            return false;
        }
    }
}
