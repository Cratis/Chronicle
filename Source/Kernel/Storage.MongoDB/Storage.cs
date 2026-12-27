// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Reactive;
using Cratis.Types;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IStorage"/> for MongoDB.
/// </summary>
/// <param name="database">The MongoDB <see cref="IDatabase"/>.</param>
/// <param name="expandoObjectConverter"><see cref="Json.IExpandoObjectConverter"/> for conversions.</param>
/// <param name="jsonSerializerOptions">The global <see cref="JsonSerializerOptions"/>.</param>
/// <param name="sinkFactories"><see cref="IInstancesOf{T}"/> for getting all <see cref="ISinkFactory"/> instances.</param>
/// <param name="jobsStorage">The <see cref="Cratis.Choreography.Storage.IJobsStorage"/> the job system resolves through.</param>
/// <param name="options"><see cref="ChronicleOptions"/>.</param>
/// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
/// <param name="systemEventStoreRelocation"><see cref="ISystemEventStoreRelocation"/> for moving the System event store's databases.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
/// <param name="sinkConfigurations">The <see cref="ISinkConfigurations"/> resolving named sinks; none configured when omitted.</param>
/// <param name="createObserverStateStorage">The factory for observer state storage with telemetry, if configured.</param>
/// <param name="snapshotBranches">The <see cref="Chronicle.Storage.Sinks.Overlays.ISnapshotBranches"/> keeping what branches see of their origin; branches see their origin live when omitted.</param>
public class Storage(
    IDatabase database,
    Json.IExpandoObjectConverter expandoObjectConverter,
    JsonSerializerOptions jsonSerializerOptions,
    IInstancesOf<ISinkFactory> sinkFactories,
    Cratis.Choreography.Storage.IJobsStorage jobsStorage,
    IOptions<ChronicleOptions> options,
    ILoggerFactory loggerFactory,
    ISystemEventStoreRelocation systemEventStoreRelocation,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
    ISinkConfigurations? sinkConfigurations = null,
    Func<IEventStoreNamespaceDatabase, IObserverStateStorage>? createObserverStateStorage = null,
    Chronicle.Storage.Sinks.Overlays.ISnapshotBranches? snapshotBranches = null) : IStorage
{
    readonly ConcurrentDictionary<EventStoreName, IEventStoreStorage> _eventStores = new(CaseInsensitiveEventStoreNameComparer.Instance);

    /// <inheritdoc/>
    public ISystemStorage System => new SystemStorage(database);

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor>> ReadGenerationFloors() => ReadGenerationFloors(CancellationToken.None);

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventStoreName, Concepts.Projections.Generations.Enablement.GenerationFloor>> ReadGenerationFloors(CancellationToken cancellationToken) =>
        new ClusterStorage(database, expandoObjectConverter, jsonSerializerOptions, jobsStorage, options, loggerFactory).ReadGenerationFloors(cancellationToken);

    /// <inheritdoc/>
    public Task<string?> FindMisplacedSystemEventStoreData() => systemEventStoreRelocation.FindMisplacedData();

    /// <inheritdoc/>
    public Task<string?> FindRetainedLegacySystemEventStoreData() => systemEventStoreRelocation.FindRetainedLegacyData();

    /// <inheritdoc/>
    public Task MoveSystemEventStoreTo(SystemEventStoreLocation location) => systemEventStoreRelocation.MoveTo(location);

    /// <inheritdoc/>
    public async Task<IEnumerable<EventStoreName>> GetEventStores()
    {
        var collection = GetCollection();
        using var result = await collection.FindAsync(_ => true);
        return (await result.ToListAsync()).Select(_ => _.Name);
    }

    /// <inheritdoc/>
    public Task<NamespaceDatabaseComparison> CompareNamespaceDatabases(EventStoreName first, EventStoreName second, EventStoreNamespaceName @namespace) =>
        NamespaceDatabases.Compare(database, first, second, @namespace, loggerFactory.CreateLogger<ClusterStorage>());

    /// <inheritdoc/>
    public async Task VerifyRehearsalDatabaseOwnership(EventStoreName eventStore, EventStoreNamespaceName @namespace, string? databaseName) =>
        await RehearsalDatabaseOwnership.Verify(database, options.Value, await GetEventStores(), eventStore, @namespace, databaseName);

    /// <inheritdoc/>
    public async Task<bool> HasEventStore(EventStoreName eventStore)
    {
        var collection = GetCollection();
        var count = await collection.CountDocumentsAsync(_ => _.Name == eventStore);
        return count > 0;
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<EventStoreName>> ObserveEventStores()
    {
        var collection = GetCollection();
        return new TransformingSubject<IEnumerable<EventStore>, IEnumerable<EventStoreName>>(
            collection.Observe(),
            _ => _.Select(es => es.Name)
                  .Where(name => !string.IsNullOrWhiteSpace(name.Value) && name != EventStoreName.NotSet));
    }

    /// <inheritdoc/>
    public IEventStoreStorage GetEventStore(EventStoreName eventStore)
    {
        ThrowIfEventStoreNameIsInvalid(eventStore);

        if (_eventStores.TryGetValue(eventStore, out var existing))
        {
            return existing;
        }

        var collection = GetCollection();

        // Use Task.Run to avoid deadlocking Orleans grain task schedulers: the async continuations inside this
        // call must not be posted back to the Orleans ActivationTaskScheduler, which would be the case if called
        // directly with GetAwaiter().GetResult() from within a grain method.
        Task.Run(() => DuplicateKeyConvergence.UpsertWithRetry(() => collection.ReplaceOneAsync(_ => _.Name == eventStore, new EventStore(eventStore), new ReplaceOptions { IsUpsert = true })))
            .GetAwaiter()
            .GetResult();

        return _eventStores.GetOrAdd(eventStore, CreateEventStoreStorage);
    }

    /// <inheritdoc/>
    public IEventStoreStorage GetEventStoreWithoutProvisioning(EventStoreName eventStore) =>
        _eventStores.TryGetValue(eventStore, out var existing) ? existing : CreateEventStoreStorage(eventStore);

    /// <inheritdoc/>
    public void Clear() => _eventStores.Clear();

    EventStoreStorage CreateEventStoreStorage(EventStoreName eventStore)
    {
        EventStoreStorage? created = null;
        created = new EventStoreStorage(
            eventStore,
            database.GetEventStoreDatabase(eventStore),
            expandoObjectConverter,
            jsonSerializerOptions,
            @namespace => Chronicle.Storage.Sinks.Overlays.BranchSinks.For(
                @namespace,
                name => new Chronicle.Storage.Sinks.Sinks(eventStore, name, sinkFactories, sinkConfigurations),
                () => created!,
                snapshotBranches),
            jobsStorage,
            options,
            loggerFactory,
            mutationDigestKeys,
            createObserverStateStorage);

        return created;
    }

    void ThrowIfEventStoreNameIsInvalid(EventStoreName eventStore)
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

    IMongoCollection<EventStore> GetCollection() => database.GetCollection<EventStore>(WellKnownCollectionNames.EventStores);
}
