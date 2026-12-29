// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Captures;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.EventSources;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ExternalServices;
using Cratis.Chronicle.Storage.MongoDB.Captures;
using Cratis.Chronicle.Storage.MongoDB.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;
using Cratis.Chronicle.Storage.MongoDB.EventSources;
using Cratis.Chronicle.Storage.MongoDB.ExternalServices;
using Cratis.Chronicle.Storage.MongoDB.Namespaces;
using Cratis.Chronicle.Storage.MongoDB.Observation;
using Cratis.Chronicle.Storage.MongoDB.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Storage.MongoDB.Observation.Reactors;
using Cratis.Chronicle.Storage.MongoDB.Observation.Reducers;
using Cratis.Chronicle.Storage.MongoDB.Observation.Webhooks;
using Cratis.Chronicle.Storage.MongoDB.Projections;
using Cratis.Chronicle.Storage.MongoDB.Seeding;
using Cratis.Chronicle.Storage.MongoDB.SequenceQueries;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Storage.Observation.Reactors;
using Cratis.Chronicle.Storage.Observation.Reducers;
using Cratis.Chronicle.Storage.Observation.Webhooks;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Seeding;
using Cratis.Chronicle.Storage.SequenceQueries;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreStorage"/> for MongoDB.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventStoreStorage"/> class.
/// </remarks>
/// <param name="eventStore"><see cref="EventStore"/> the storage is for.</param>
/// <param name="eventStoreDatabase"><see cref="IEventStoreDatabase"/> to use.</param>
/// <param name="expandoObjectConverter"><see cref="Json.IExpandoObjectConverter"/> for conversions.</param>
/// <param name="jsonSerializerOptions">The global <see cref="JsonSerializerOptions"/>.</param>
/// <param name="sinksFactory"><see cref="ISinks"/> for getting all <see cref="ISinkFactory"/> instances.</param>
/// <param name="jobsStorage">The <see cref="Cratis.Choreography.Storage.IJobsStorage"/> resolving jobs storage for an event store namespace.</param>
/// <param name="options"><see cref="ChronicleOptions"/>.</param>
/// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
/// <param name="createObserverStateStorage">The factory for observer state storage with telemetry, if configured.</param>
public class EventStoreStorage(
    EventStoreName eventStore,
    IEventStoreDatabase eventStoreDatabase,
    Json.IExpandoObjectConverter expandoObjectConverter,
    JsonSerializerOptions jsonSerializerOptions,
    SinksFactory sinksFactory,
    Cratis.Choreography.Storage.IJobsStorage jobsStorage,
    IOptions<ChronicleOptions> options,
    ILoggerFactory loggerFactory,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
    Func<IEventStoreNamespaceDatabase, IObserverStateStorage>? createObserverStateStorage = null) : IEventStoreStorage, IHaveNamespaceIncarnations
{
    readonly ConcurrentDictionary<(EventStoreNamespaceName Logical, string? Physical), IEventStoreNamespaceStorage> _namespaces = new();
    readonly Occurrences.OccurrencesStorage _occurrences = new(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Occurrences).Database);
    long _forgetGeneration;

    /// <inheritdoc/>
    public Chronicle.Storage.Generations.IGenerationInitializationStorage GenerationInitialization { get; } = new Generations.GenerationInitializationStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.GenerationInitialization));

    /// <inheritdoc/>
    public IConstraintReindexObligationStorage ConstraintReindexObligations { get; } = new ConstraintReindexObligationStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.ConstraintReindexObligations));

    /// <inheritdoc/>
    public Chronicle.Storage.Registrations.IRegistrationIntentStorage RegistrationIntents { get; } = new Registrations.RegistrationIntentStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.RegistrationIntents).Database);

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.ITriggerDefinitionsStorage TriggerDefinitions { get; } = new Occurrences.TriggerDefinitionsStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.TriggerDefinitions).Database);

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IOccurrencesStorage Occurrences => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.ILifecycleFanOutStorage LifecycleFanOut { get; } = new Occurrences.LifecycleFanOutStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.LifecycleFanOutIntents).Database);

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IScheduleStorage Schedules => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Generations.IGenerationFloorStorage GenerationFloor { get; } = new Generations.GenerationFloorStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.GenerationFloor));

    /// <inheritdoc/>
    public IUniqueConstraintEncodingStorage UniqueConstraintEncoding { get; } = new Events.Constraints.UniqueConstraintEncodingStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.UniqueConstraintEncodingKey));

    /// <inheritdoc/>
    public EventStoreName EventStore { get; } = eventStore;

    /// <inheritdoc/>
    public INamespaceStorage Namespaces { get; } = new NamespaceStorage(
        eventStoreDatabase,
        loggerFactory.CreateLogger<NamespaceStorage>(),
        new NamespaceLifecycleStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles)));

    /// <inheritdoc/>
    public INamespaceLifecycleStorage NamespaceLifecycles { get; } = new NamespaceLifecycleStorage(eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles));

    /// <inheritdoc/>
    public IEventTypesStorage EventTypes { get; } = new EventTypeRegistry(new EventTypesStorage(eventStore, eventStoreDatabase, loggerFactory.CreateLogger<EventTypesStorage>()));

    /// <inheritdoc/>
    public IEventSourcesStorage EventSources { get; } = new EventSourcesStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IObserverDefinitionsStorage Observers { get; } = new ObserverDefinitionRegistry(new ObserverDefinitionsStorage(eventStoreDatabase));

    /// <inheritdoc/>
    public IReactorDefinitionsStorage Reactors { get; } = new ReactorDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IReducerDefinitionsStorage Reducers { get; } = new ReducerDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IProjectionDefinitionsStorage Projections { get; } = new ProjectionDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IProjectionDefinitionHistoryStorage ProjectionDefinitionHistory { get; } = new ProjectionDefinitionHistoryStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IWebhookDefinitionsStorage Webhooks { get; } = new WebhookDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IWebhookSigningKeysStorage WebhookSigningKeys { get; } = new WebhookSigningKeysStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IExternalServiceDefinitionsStorage ExternalServices { get; } = new ExternalServiceDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public ISequenceQueryStorage SequenceQueries { get; } = new SequenceQueryStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public ICapturesStorage Captures { get; } = new CapturesStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IEventStoreSubscriptionDefinitionsStorage EventStoreSubscriptions { get; } = new EventStoreSubscriptionDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IConstraintsStorage Constraints { get; } = new ConstraintsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IReadModelDefinitionsStorage ReadModels { get; } = new ReadModelDefinitionsStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public IEventSeedingStorage EventSeeding { get; } = new EventSeedingStorage(eventStoreDatabase);

    /// <inheritdoc/>
    public async Task<bool> IsInitialized() => await eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Initialization)
        .CountDocumentsAsync(new BsonDocument("_id", 1)) > 0;

    /// <inheritdoc/>
    public Task MarkInitialized() => DuplicateKeyConvergence.UpsertWithRetry(() => eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Initialization)
        .UpdateOneAsync(new BsonDocument("_id", 1), new BsonDocument("$setOnInsert", new BsonDocument("_id", 1)), new UpdateOptions { IsUpsert = true }));

    /// <inheritdoc/>
    public async Task<bool> AreObserversInitialized() => await eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Initialization)
        .CountDocumentsAsync(new BsonDocument("_id", 2)) > 0;

    /// <inheritdoc/>
    public Task MarkObserversInitialized() => DuplicateKeyConvergence.UpsertWithRetry(() => eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Initialization)
        .UpdateOneAsync(new BsonDocument("_id", 2), new BsonDocument("$setOnInsert", new BsonDocument("_id", 2)), new UpdateOptions { IsUpsert = true }));

    /// <inheritdoc/>
    public async Task<bool> IsSinkProvenanceInventoryComplete() => await eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Initialization)
        .CountDocumentsAsync(new BsonDocument("_id", 3)) > 0;

    /// <inheritdoc/>
    public Task MarkSinkProvenanceInventoryComplete() => DuplicateKeyConvergence.UpsertWithRetry(() => eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Initialization)
        .UpdateOneAsync(new BsonDocument("_id", 3), new BsonDocument("$setOnInsert", new BsonDocument("_id", 3)), new UpdateOptions { IsUpsert = true }));

    /// <inheritdoc/>
    public IEventStoreNamespaceStorage GetNamespace(EventStoreNamespaceName @namespace)
    {
        while (true)
        {
            var key = (@namespace, eventStoreDatabase.ResolveStorageName(@namespace));
            if (_namespaces.TryGetValue(key, out var instance))
            {
                return instance;
            }

            // A forget that overlaps this creation may dispose the handle before the storage is published, and its
            // eviction may run before the publish. Publish only storage built without an overlapping forget.
            var generation = Volatile.Read(ref _forgetGeneration);
            var created = CreateNamespace(@namespace);
            var published = _namespaces.GetOrAdd(key, created);
            if (Volatile.Read(ref _forgetGeneration) == generation)
            {
                return published;
            }

            // Whoever built it, the published storage may hold the forgotten handle; drop it and open a fresh one.
            _namespaces.TryRemove(KeyValuePair.Create(key, published));
        }
    }

    /// <inheritdoc/>
    public INamespaceMarkerStorage GetNamespaceMarker(EventStoreNamespaceName @namespace) => options.Value.Features.SeparateRecreatedNamespaceData
        ? new CurrentNamespaceMarker(this, @namespace)
        : Marker(eventStoreDatabase.GetNamespaceDatabase(@namespace));

    /// <inheritdoc/>
    public Task<bool> HasOwnNamespaceData(EventStoreNamespaceName @namespace) => eventStoreDatabase.GetNamespaceDatabase(@namespace).HasOwnDatabase();

    /// <inheritdoc/>
    public Task<string?> GetNamespaceDatabaseName(EventStoreNamespaceName @namespace, bool requireRemovable = false) =>
        Task.FromResult<string?>(eventStoreDatabase.GetNamespaceDatabase(@namespace).GetDatabaseName(requireRemovable));

    /// <inheritdoc/>
    public Task<bool> NamespaceDataRemains(EventStoreNamespaceName @namespace) => HasOwnNamespaceData(@namespace);

    /// <inheritdoc/>
    public Task<bool> NamespaceDataRemains(NamespaceLifecycle removal) =>
        eventStoreDatabase.AtCheckpoint(removal, db => db.HasOwnDatabase());

    /// <inheritdoc/>
    public Task<NamespaceDataReservation?> ReserveRecreatedNamespaceData(EventStoreNamespaceName name, long afterGeneration) =>
        EventStore == EventStoreName.System
            ? Task.FromResult<NamespaceDataReservation?>(null)
            : new NamespaceDataReservations(eventStoreDatabase, NamespaceLifecycles, Namespaces).Reserve(name, afterGeneration);

    /// <inheritdoc/>
    public async Task DropNamespace(EventStoreNamespaceName @namespace)
    {
        await eventStoreDatabase.GetNamespaceDatabase(@namespace).Drop();
        await ForgetNamespace(@namespace);
    }

    /// <inheritdoc/>
    public async Task DropNamespaceForIncarnation(NamespaceLifecycle removal)
    {
        if (!await StillRemoving())
        {
            return;
        }

        if (await eventStoreDatabase.AtCheckpoint(removal, db => db.Drop(StillRemoving)))
        {
            // A delayed success must not evict the later incarnation's handles.
            if (await StillRemoving()) await ForgetNamespace(removal.Namespace);
        }

        async Task<bool> StillRemoving()
        {
            var current = await NamespaceLifecycles.Get(removal.Namespace);
            if (NamespaceRemovalStages.IsIssuingDrop(current, removal))
            {
                return true;
            }

            loggerFactory.CreateLogger<EventStoreStorage>().NamespaceDropSkipped(EventStore.Value, removal.Namespace.Value);
            return false;
        }
    }

    /// <inheritdoc/>
    public Task ForgetNamespace(EventStoreNamespaceName @namespace)
    {
        // Forget the database handle before evicting the cached storage, so that a concurrent GetNamespace cannot
        // cache storage holding a handle that is about to be disposed. Moving the generation first makes a
        // GetNamespace that already obtained the old handle discard what it publishes and open a fresh one.
        Interlocked.Increment(ref _forgetGeneration);
        eventStoreDatabase.ForgetNamespace(@namespace);
        foreach (var key in _namespaces.Keys)
        {
            if (key.Logical == @namespace || (options.Value.Features.SeparateRecreatedNamespaceData && SharesLocation(key.Logical, @namespace)))
            {
                _namespaces.TryRemove(key, out _);
            }
        }
        return Task.CompletedTask;
    }

    static bool SharesLocation(EventStoreNamespaceName candidate, EventStoreNamespaceName released) =>
        string.Equals(candidate.Value, released.Value, StringComparison.OrdinalIgnoreCase) ||
        (BranchScope.TryParse(candidate, out var scope) && string.Equals(scope.Namespace.Value, released.Value, StringComparison.OrdinalIgnoreCase));

    static NamespaceMarkerStorage Marker(IEventStoreNamespaceDatabase db) => new(db.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceMarker));

    async Task<T> AtMarker<T>(EventStoreNamespaceName @namespace, Func<INamespaceMarkerStorage, Task<T>> operation)
    {
        // Resolve after the lifecycle CAS. A closing scope uses its checkpoint, not a later base incarnation.
        var checkpoint = await NamespaceLifecycles.Get(@namespace);
        if (checkpoint is not null && (checkpoint.StorageName is not null || checkpoint.OperationId != Guid.Empty))
        {
            return await eventStoreDatabase.AtCheckpoint(checkpoint, db => operation(Marker(db)));
        }
        return await operation(Marker(eventStoreDatabase.GetNamespaceDatabase(@namespace)));
    }

    EventStoreNamespaceStorage CreateNamespace(EventStoreNamespaceName @namespace) =>
        new(
            EventStore,
            @namespace,
            eventStoreDatabase.GetNamespaceDatabase(@namespace),
            EventTypes,
            expandoObjectConverter,
            jsonSerializerOptions,
            sinksFactory(@namespace),
            jobsStorage,
            options,
            loggerFactory,
            mutationDigestKeys,
            createObserverStateStorage,
            (eventSequenceId, eventSequence) => Chronicle.Storage.EventSequences.Branches.BranchEventSequences.For(@namespace, eventSequenceId, eventSequence, () => this));

    sealed class CurrentNamespaceMarker(EventStoreStorage owner, EventStoreNamespaceName name) : INamespaceMarkerStorage
    {
        public Task<NamespaceMarker?> Get() => owner.AtMarker(name, marker => marker.Get());

        public Task<bool> TryOpen(NamespaceIncarnationId incarnation, NamespaceIncarnationId? previous) =>
            owner.AtMarker(name, marker => marker.TryOpen(incarnation, previous));

        public Task<bool> TryClose(NamespaceIncarnationId incarnation) => owner.AtMarker(name, marker => marker.TryClose(incarnation));
    }
}
