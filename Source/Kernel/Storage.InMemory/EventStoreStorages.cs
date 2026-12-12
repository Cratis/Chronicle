// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Types;

namespace Cratis.Chronicle.Storage.InMemory;

/// <summary>
/// Represents the process-wide registry of in-memory <see cref="IEventStoreStorage"/> instances.
/// </summary>
/// <remarks>
/// <para>
/// Both <see cref="Storage"/> (node-level <see cref="IStorage"/>) and <see cref="ClusterStorage"/>
/// (<see cref="IClusterStorage"/>) resolve event-store storage through this single registry, so the
/// same in-memory event log is observed regardless of which entry point is used.
/// </para>
/// <para>
/// The registry fans changes out over an internal subject that is never handed to a caller. Every caller of
/// <see cref="Observe"/> gets its own subject, because callers complete the subject they are given when their
/// connection goes away (see <see cref="Reactive.ObservableExtensions.CompletedBy{TResult}"/>) and completing a
/// shared subject would silently end event-store observation for every other caller in the process.
/// </para>
/// </remarks>
/// <param name="sinkFactories">All discovered <see cref="ISinkFactory"/> instances.</param>
/// <param name="jobsStorage">The <see cref="Cratis.Choreography.Storage.IJobsStorage"/> resolving jobs storage for a scope and namespace.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
/// <param name="sinkConfigurations">The <see cref="ISinkConfigurations"/> resolving named sinks; none configured when omitted.</param>
/// <param name="snapshotBranches">The <see cref="Cratis.Chronicle.Storage.Sinks.Overlays.ISnapshotBranches"/> keeping what branches see of their origin; branches see their origin live when omitted.</param>
public sealed class EventStoreStorages(
    IInstancesOf<ISinkFactory> sinkFactories,
    Cratis.Choreography.Storage.IJobsStorage jobsStorage,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
    ISinkConfigurations? sinkConfigurations = null,
    Cratis.Chronicle.Storage.Sinks.Overlays.ISnapshotBranches? snapshotBranches = null) : IDisposable
{
    readonly ConcurrentDictionary<EventStoreName, IEventStoreStorage> _eventStores = new();
    readonly ConcurrentDictionary<EventStoreName, Generations.GenerationFloorStorage> _generationFloors = new();
    readonly Func<EventStoreName, IEventTypesStorage>? _eventTypesFactory;

    readonly Subject<IEnumerable<EventStoreName>> _changes = new();

    readonly Lock _publishing = new();

    /// <summary>
    /// Initializes a registry with an event-types storage factory for in-process composition.
    /// </summary>
    /// <param name="sinkFactories">The available sink factories.</param>
    /// <param name="jobsStorage">The jobs storage.</param>
    /// <param name="eventTypesFactory">The event-types storage factory.</param>
    /// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
    internal EventStoreStorages(
        IInstancesOf<ISinkFactory> sinkFactories,
        Cratis.Choreography.Storage.IJobsStorage jobsStorage,
        Func<EventStoreName, IEventTypesStorage> eventTypesFactory,
        IEventSequenceMutationDigestKeys mutationDigestKeys)
        : this(sinkFactories, jobsStorage, mutationDigestKeys)
    {
        _eventTypesFactory = eventTypesFactory;
    }

    /// <summary>
    /// Gets all the <see cref="EventStoreName">event stores</see> currently registered.
    /// </summary>
    public IEnumerable<EventStoreName> Names => [.. _eventStores.Keys];

    /// <summary>
    /// Creates an observable stream of the registered <see cref="EventStoreName">event stores</see>, seeded with the
    /// current set and updated as event stores are added.
    /// </summary>
    /// <returns>A subject dedicated to the caller, which the caller owns and may complete.</returns>
    /// <remarks>
    /// Each call returns its own subject - the same semantics the MongoDB implementation provides by handing out a
    /// fresh <see cref="BehaviorSubject{T}"/> per call. Completing it unsubscribes only that caller.
    /// </remarks>
    public ISubject<IEnumerable<EventStoreName>> Observe()
    {
        var subject = new ReplaySubject<IEnumerable<EventStoreName>>(1);
        IDisposable subscription;

        // Subscribing and seeding have to happen against a consistent set, or an event store added in between is
        // missed entirely - which is exactly when stores appear, since every connecting client ensures its own.
        lock (_publishing)
        {
            subscription = _changes.Subscribe(subject.OnNext);
            subject.OnNext(Names);
        }

        subject.Subscribe(_ => { }, _ => { }, subscription.Dispose);

        return subject;
    }

    /// <summary>
    /// Determines whether the registry contains a specific <see cref="EventStoreName"/>.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to check for.</param>
    /// <returns>True if present, false otherwise.</returns>
    public bool Has(EventStoreName eventStore) => _eventStores.ContainsKey(eventStore);

    /// <summary>
    /// Gets or creates the <see cref="IEventStoreStorage"/> for a specific <see cref="EventStoreName"/>.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to get storage for.</param>
    /// <param name="sinksFactory">Optional <see cref="SinksFactory"/> to use; when omitted a default factory is created from the discovered sink factories.</param>
    /// <returns>The <see cref="IEventStoreStorage"/> for the event store.</returns>
    public IEventStoreStorage GetOrCreate(EventStoreName eventStore, SinksFactory? sinksFactory = null)
    {
        if (_eventStores.TryGetValue(eventStore, out var existing))
        {
            return existing;
        }

        var sinks = sinksFactory ?? CreateDefaultSinksFactory(eventStore);
        var created = _eventTypesFactory is null
            ? new EventStoreStorage(eventStore, sinks, jobsStorage, mutationDigestKeys)
            : new EventStoreStorage(eventStore, sinks, jobsStorage, _eventTypesFactory, mutationDigestKeys);
        created.GenerationFloor = _generationFloors.GetOrAdd(eventStore, _ => new Generations.GenerationFloorStorage());
        var storage = _eventStores.GetOrAdd(eventStore, created);

        if (ReferenceEquals(storage, created))
        {
            Publish();
        }

        return storage;
    }

    /// <summary>
    /// Reads the preserved floors without recreating registered stores.
    /// </summary>
    /// <returns>The durable floors.</returns>
    public Task<IReadOnlyDictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor>> ReadGenerationFloors() => ReadGenerationFloors(CancellationToken.None);

    /// <summary>
    /// Reads the preserved floors without recreating registered stores.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The durable floors.</returns>
    public async Task<IReadOnlyDictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor>> ReadGenerationFloors(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var floors = new Dictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor?>();
        foreach (var pair in _generationFloors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            floors.Add(pair.Key, await pair.Value.Get());
        }
        return floors.Where(_ => _.Value is not null).ToDictionary(_ => _.Key, _ => _.Value!);
    }

    /// <summary>
    /// Clears all registered event stores.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when an event store has recorded generation initialization.</exception>
    public void Clear()
    {
        if (_eventStores.Values.Any(store => ((Generations.GenerationInitializationStorage)store.GenerationInitialization).HasReceipts))
        {
            throw new InvalidOperationException("Kernel state reset is refused for an initialized generation store.");
        }
        _eventStores.Clear();
        Publish();
    }

    /// <inheritdoc/>
    public void Dispose() => _changes.Dispose();

    void Publish()
    {
        lock (_publishing)
        {
            _changes.OnNext([.. _eventStores.Keys]);
        }
    }

    SinksFactory CreateDefaultSinksFactory(EventStoreName eventStore) =>
        @namespace => Cratis.Chronicle.Storage.Sinks.Overlays.BranchSinks.For(
            @namespace,
            name => new Cratis.Chronicle.Storage.Sinks.Sinks(eventStore, name, sinkFactories, sinkConfigurations),
            () => GetOrCreate(eventStore),
            snapshotBranches);
}
