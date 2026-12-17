// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.EventSequences;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Owns one independently connected client and reactor per application. All observe the same event log.
/// </summary>
internal sealed class CalibrationCohort : IDisposable
{
    readonly List<ChronicleClient> _clients = [];
    readonly List<ILoggerFactory> _logs = [];
    readonly IEventStore?[] _stores;
    readonly ChaosReactor _reactor;
    readonly string _connection;
    readonly string _storeName;
    readonly string? _logDirectory;
    readonly Lock _markerLock = new();
    (string Id, TaskCompletionSource[] Deliveries)? _marker;

    /// <summary>Initializes a new instance of the <see cref="CalibrationCohort"/> class.</summary>
    /// <param name="size">The number of independent clients.</param>
    /// <param name="connection">The two-kernel connection string.</param>
    /// <param name="storeName">The shared, run-specific store.</param>
    /// <param name="sideLedger">The Chaos reactor delivery ledger.</param>
    /// <param name="logDirectory">Where each client writes its connection log, or none to log nothing.</param>
    internal CalibrationCohort(int size, string connection, string storeName, SideLedger sideLedger, string? logDirectory = null)
    {
        _logDirectory = logDirectory;
        _stores = new IEventStore?[size];
        _connection = connection;
        _storeName = storeName;
        _reactor = new(sideLedger);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var client in _clients) client.Dispose();
        foreach (var log in _logs) log.Dispose();
    }

    /// <summary>Creates a producer client with keep-alive and no automatic observer registrations.</summary>
    /// <param name="connection">The two-kernel connection string.</param>
    /// <returns>The caller-owned client.</returns>
    /// <param name="loggerFactory">Optional logger factory for the client's own logs.</param>
    internal static ChronicleClient CreateClient(string connection, ILoggerFactory? loggerFactory = null)
    {
        var options = ChronicleOptions.FromConnectionString(connection);
        options.RegistrationMode = RegistrationMode.EventTypesOnly;
        return new(options, new DefaultClientArtifactsProvider(new ChaosDiscovery("producer")), loggerFactory: loggerFactory);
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
        for (var index = 0; index < _stores.Length; index++)
        {
            ILoggerFactory? log = null;
            if (_logDirectory is not null)
            {
                log = CalibrationClientLog.CreateFactory(Path.Combine(_logDirectory, $"{index}.log"));
                _logs.Add(log);
            }

            _clients.Add(CreateClient(_connection, log));
        }

        return Task.WhenAll(Enumerable.Range(0, _stores.Length).Select(index => Register(index, cancellation)));
    }

    /// <summary>Reads every reactor's current activity once, as evidence before a fault.</summary>
    /// <param name="cancellation">The read deadline.</param>
    /// <returns>One activity reading per reactor.</returns>
    internal Task<CalibrationReactorActivity[]> Snapshot(CancellationToken cancellation) =>
        Task.WhenAll(Enumerable.Range(0, _stores.Length).Select(index => ReadActivity(index, null, cancellation)));

    /// <summary>Waits for every reactor to be active on its application's current session.</summary>
    /// <param name="endpoint">When supplied, every reactor must be registered on this silo.</param>
    /// <param name="reportTimeout">Records the last cohort snapshot when the wait is canceled.</param>
    /// <param name="cancellation">The observation deadline.</param>
    /// <returns>The observation task.</returns>
    internal async Task WaitForActive(IPEndPoint? endpoint, Func<IReadOnlyList<CalibrationReactorActivity>, Task> reportTimeout, CancellationToken cancellation)
    {
        var expectedEndpoint = endpoint?.ToString();
        CalibrationReactorActivity[]? latest = null;
        try
        {
            while (true)
            {
                var activities = await Task.WhenAll(Enumerable.Range(0, _stores.Length).Select(index => ReadActivity(index, expectedEndpoint, cancellation)));

                // Prefer the last complete poll over calls interrupted by the deadline itself.
                if (latest is null || !cancellation.IsCancellationRequested) latest = activities;
                cancellation.ThrowIfCancellationRequested();
                if (activities.All(activity => activity.Reason is null)) return;
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested && latest is not null)
        {
            await reportTimeout(latest);
            throw;
        }
    }

    /// <summary>Appends one marker and waits for every reactor to finish its Chaos handler for that exact event.</summary>
    /// <param name="producer">The store used to append the marker.</param>
    /// <param name="reportTimeout">Receives whether the append was acknowledged and which reactors handled the marker when the deadline expires.</param>
    /// <param name="cancellation">The marker observation deadline.</param>
    /// <returns>The completion task.</returns>
    /// <exception cref="InvalidOperationException">The marker append was refused.</exception>
    internal async Task Mark(IEventStore producer, Func<bool, bool[], Task> reportTimeout, CancellationToken cancellation)
    {
        var appended = false;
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
                    appended = true;
                    break;
                }
                catch (RpcException exception) when (IsTransient(exception))
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation);
                }
            }

            await Task.WhenAll(deliveries.Select(delivery => delivery.Task)).WaitAsync(cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            await reportTimeout(appended, deliveries.Select(delivery => delivery.Task.IsCompletedSuccessfully).ToArray());
            throw;
        }
        finally
        {
            lock (_markerLock) _marker = null;
        }
    }

    static string ObserverId(int index) => $"{ChaosReactor.Identifier}-{index}";

    static bool IsTransient(RpcException exception)
    {
        // While a stopped silo is still a cluster member, the survivor can answer Unknown for a call routed to a grain
        // that lived on it (OrleansMessageRejectionException). That is the failover window being measured, not a rig
        // failure; the phase deadline bounds it and each occurrence is logged.
        if (exception.StatusCode is StatusCode.Unavailable or StatusCode.Cancelled or StatusCode.DeadlineExceeded) return true;
        if (exception.StatusCode is not StatusCode.Unknown) return false;
        Console.WriteLine($"CALIBRATION transient {DateTimeOffset.UtcNow:O} {exception.Status.Detail.Split('\n')[0]}");
        return true;
    }

    static bool IsCurrentSession(IConnectionLifecycle lifecycle, ConnectionId session) => lifecycle.IsConnected && lifecycle.ConnectionId == session;

    static string FirstLine(string detail) => detail.Split('\n', 2)[0].TrimEnd('\r');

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

    async Task<CalibrationReactorActivity> ReadActivity(int index, string? expectedEndpoint, CancellationToken cancellation)
    {
        var activity = new CalibrationReactorActivity(index, expectedEndpoint);
        if (_stores[index] is not { } store) return activity;
        var lifecycle = store.Connection.Lifecycle;
        if (!lifecycle.IsConnected) return activity with { ConnectionId = lifecycle.ConnectionId.Value };
        var session = lifecycle.ConnectionId;
        activity = activity with { ProbedConnectionId = session.Value };
        var diagnosticOnly = false;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var observers = (await ((IGetServicesAsynchronously)store.Connection).GetServices(cancellation)).Observers;
            var observer = await observers.GetObserverInformation(
                new() { EventStore = store.Name, Namespace = store.Namespace, EventSequenceId = EventSequenceId.Log, ObserverId = ObserverId(index) },
                cancellation);
            activity = activity with { RunningState = observer?.RunningState, IsSubscribed = observer?.IsSubscribed };

            // Read the client's silo even for an inactive observer. A diagnostic-only call must not abort the phase.
            diagnosticOnly = observer is not { IsSubscribed: true, RunningState: ObserverRunningState.Active };
            var clients = await observers.GetConnectedClientsForObserver(
                new() { EventStore = store.Name, Namespace = store.Namespace, EventSequenceId = EventSequenceId.Log, ObserverId = ObserverId(index) },
                cancellation);
            activity = activity with { ConnectedClients = clients.Select(client => new CalibrationConnectedClient(client.ConnectionId, client.SiloAddress)).ToArray() };
        }
        catch (RpcException exception) when (IsTransient(exception) || diagnosticOnly)
        {
            activity = activity with { ErrorStatus = exception.StatusCode.ToString(), ErrorDetail = FirstLine(exception.Status.Detail) };
        }
        catch (ObjectDisposedException exception) when (diagnosticOnly || !IsCurrentSession(lifecycle, session))
        {
            activity = activity with { ErrorStatus = nameof(ObjectDisposedException), ErrorDetail = FirstLine(exception.Message) };
        }
        catch (OperationCanceledException exception) when (cancellation.IsCancellationRequested)
        {
            activity = activity with { ErrorStatus = nameof(OperationCanceledException), ErrorDetail = FirstLine(exception.Message) };
        }

        return activity with { IsConnected = lifecycle.IsConnected, ConnectionId = lifecycle.ConnectionId.Value };
    }
}
