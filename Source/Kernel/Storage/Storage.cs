// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Reactive;
using Cratis.Types;

namespace Cratis.Chronicle.Storage;

/// <summary>
/// Represents an implementation of <see cref="IStorage"/> for MongoDB.
/// </summary>
/// <param name="clusterStorage">The <see cref="IClusterStorage"/> instance.</param>
/// <param name="systemStorage">The <see cref="ISystemStorage"/> instance.</param>
/// <param name="sinkFactories"><see cref="ISinkFactory"/> instances.</param>
/// <param name="systemEventStoreRelocation">The <see cref="ISystemEventStoreRelocation"/> of the storage provider, when it has one.</param>
/// <param name="sinkConfigurations">The <see cref="ISinkConfigurations"/> resolving named sinks; none configured when omitted.</param>
/// <param name="snapshotBranches">The <see cref="Sinks.Overlays.ISnapshotBranches"/> keeping what branches see of their origin; branches see their origin live when omitted.</param>
public class Storage(
    IClusterStorage clusterStorage,
    ISystemStorage systemStorage,
    IInstancesOf<ISinkFactory> sinkFactories,
    ISystemEventStoreRelocation? systemEventStoreRelocation = null,
    ISinkConfigurations? sinkConfigurations = null,
    Sinks.Overlays.ISnapshotBranches? snapshotBranches = null) : IStorage
{
    readonly ConcurrentDictionary<EventStoreName, IEventStoreStorage> _eventStores = new(CaseInsensitiveEventStoreNameComparer.Instance);

    /// <inheritdoc/>
    public ISystemStorage System => systemStorage;

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor>> ReadGenerationFloors() =>
        clusterStorage.ReadGenerationFloors();

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor>> ReadGenerationFloors(CancellationToken cancellationToken) =>
        clusterStorage.ReadGenerationFloors(cancellationToken);

    /// <inheritdoc/>
    public Task<string?> FindMisplacedSystemEventStoreData() =>
        systemEventStoreRelocation?.FindMisplacedData() ?? Task.FromResult<string?>(null);

    /// <inheritdoc/>
    public Task<string?> FindRetainedLegacySystemEventStoreData() =>
        systemEventStoreRelocation?.FindRetainedLegacyData() ?? Task.FromResult<string?>(null);

    /// <inheritdoc/>
    public Task MoveSystemEventStoreTo(SystemEventStoreLocation location) =>
        systemEventStoreRelocation?.MoveTo(location) ?? Task.CompletedTask;

    /// <inheritdoc/>
    public async Task<IEnumerable<EventStoreName>> GetEventStores() => (await clusterStorage.GetEventStores()).Where(IsListed);

    /// <inheritdoc/>
    public Task<NamespaceDatabaseComparison> CompareNamespaceDatabases(EventStoreName first, EventStoreName second, EventStoreNamespaceName @namespace) =>
        clusterStorage.CompareNamespaceDatabases(first, second, @namespace);

    /// <inheritdoc/>
    public Task VerifyRehearsalDatabaseOwnership(EventStoreName eventStore, EventStoreNamespaceName @namespace, string? databaseName) =>
        clusterStorage.VerifyRehearsalDatabaseOwnership(eventStore, @namespace, databaseName);

    /// <inheritdoc/>
    public async Task<bool> HasEventStore(EventStoreName eventStore)
    {
        var eventStores = await GetEventStores();
        return eventStores.Any(es => es == eventStore);
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<EventStoreName>> ObserveEventStores() =>
        new TransformingSubject<IEnumerable<EventStoreName>, IEnumerable<EventStoreName>>(
            clusterStorage.ObserveEventStores(),
            names => names.Where(IsListed));

    /// <inheritdoc/>
    public IEventStoreStorage GetEventStore(EventStoreName eventStore)
    {
        ThrowIfEventStoreNameIsInvalid(eventStore);

        if (_eventStores.TryGetValue(eventStore, out var existing))
        {
            return existing;
        }

        // TODO: This logic should be replaced by formalizing event stores as a Grain and it ensuring existence. Service layer should do this.
        // Use Task.Run to avoid deadlocking Orleans grain task schedulers: the async continuations inside these
        // methods must not be posted back to the Orleans ActivationTaskScheduler, which would be the case if called
        // directly with GetAwaiter().GetResult() from within a grain method.
        // The storage is created first: creating it validates the name and throws for one that cannot be resolved,
        // and such a name must never be registered.
        // A rehearsal or branch gets sinks overlaying its origin, resolved through this event store once it exists.
        var created = CreateEventStoreStorage(eventStore);

        var eventStores = Task.Run(clusterStorage.GetEventStores).GetAwaiter().GetResult();
        var existingEventStore = eventStores.SingleOrDefault(e => e == eventStore);
        if (existingEventStore is null)
        {
            Task.Run(() => clusterStorage.SaveEventStore(eventStore)).GetAwaiter().GetResult();
        }

        return _eventStores.GetOrAdd(eventStore, created);
    }

    /// <inheritdoc/>
    public IEventStoreStorage GetEventStoreWithoutProvisioning(EventStoreName eventStore) =>
        _eventStores.TryGetValue(eventStore, out var existing) ? existing : CreateEventStoreStorage(eventStore);

    /// <inheritdoc/>
    public void Clear() => _eventStores.Clear();

    static bool IsListed(EventStoreName name) => !string.IsNullOrWhiteSpace(name?.Value) && name != EventStoreName.NotSet;

    static void ThrowIfEventStoreNameIsInvalid(EventStoreName eventStore)
    {
        if (eventStore is null || string.IsNullOrWhiteSpace(eventStore.Value))
        {
            throw new InvalidEventStoreName(eventStore!, "EventStoreName cannot be null, empty or whitespace.");
        }

        if (eventStore == EventStoreName.NotSet)
        {
            throw new InvalidEventStoreName(eventStore, "EventStoreName cannot be '[NotSet]'. It must be properly configured.");
        }
    }

    IEventStoreStorage CreateEventStoreStorage(EventStoreName eventStore)
    {
        IEventStoreStorage? created = null;
        created = clusterStorage.CreateStorageForEventStore(
            eventStore,
            (eventStoreNamespaceName) => Sinks.Overlays.BranchSinks.For(
                eventStoreNamespaceName,
                @namespace => new Sinks.Sinks(eventStore, @namespace, sinkFactories, sinkConfigurations),
                () => created!,
                snapshotBranches));
        return created;
    }
}
