// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Alerts;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Chronicle.Storage.MongoDB.Changes;
using Cratis.Chronicle.Storage.MongoDB.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.EventSequences.Mutations;
using Cratis.Chronicle.Storage.MongoDB.Identities;
using Cratis.Chronicle.Storage.MongoDB.Keys;
using Cratis.Chronicle.Storage.MongoDB.Observation;
using Cratis.Chronicle.Storage.MongoDB.Patterns;
using Cratis.Chronicle.Storage.MongoDB.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Recommendations;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Patterns;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Recommendations;
using Cratis.Chronicle.Storage.Seeding;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreNamespaceStorage"/> for MongoDB.
/// </summary>
public class EventStoreNamespaceStorage : IEventStoreNamespaceStorage
{
    readonly Occurrences.OccurrencesStorage _occurrences;
    readonly ScheduledAppends.ScheduledAppendsStorage _scheduledAppends;
    readonly EventStoreName _eventStore;

    readonly EventStoreNamespaceName _namespace;
    readonly IEventStoreNamespaceDatabase _eventStoreNamespaceDatabase;
    readonly IEventConverter _converter;
    readonly IEventTypesStorage _eventTypesStorage;
    readonly Json.IExpandoObjectConverter _expandoObjectConverter;
    readonly JsonSerializerOptions _jsonSerializerOptions;
    readonly ILoggerFactory _loggerFactory;
    readonly long _maxBytesPerReadBatch;
    readonly Func<EventSequenceId, IEventSequenceStorage, IEventSequenceStorage>? _eventSequenceFor;
    readonly ConcurrentDictionary<EventSequenceId, IEventSequenceStorage> _eventSequences = new();
    readonly ConcurrentDictionary<EventSequenceId, IUniqueConstraintsStorage> _uniqueConstraints = new();
    readonly ConcurrentDictionary<EventSequenceId, IUniqueEventTypesConstraintsStorage> _uniqueEventTypesConstraints = new();
    readonly ConcurrentDictionary<EventSequenceId, IClosedStreamsConstraintStorage> _closedStreamsConstraints = new();
    readonly Lazy<Choreography.Storage.JobsStorage> _jobs;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreNamespaceStorage"/> class.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the storage is for.</param>
    /// <param name="namespace"><see cref="EventStoreNamespaceName"/> the storage is for.</param>
    /// <param name="eventStoreNamespaceDatabase">Provider for <see cref="IEventStoreNamespaceDatabase"/> to use.</param>
    /// <param name="eventTypesStorage">The <see cref="IEventTypesStorage"/> for working with the schema types.</param>
    /// <param name="expandoObjectConverter"><see cref="Json.IExpandoObjectConverter"/> for converting between expando object and json objects.</param>
    /// <param name="jsonSerializerOptions">The global <see cref="JsonSerializerOptions"/>.</param>
    /// <param name="sinks"><see cref="ISinks"/> for getting all <see cref="ISinkFactory"/> instances.</param>
    /// <param name="jobsStorage">The <see cref="Choreography.Storage.IJobsStorage"/> resolving jobs storage for an event store namespace.</param>
    /// <param name="options"><see cref="ChronicleOptions"/>.</param>
    /// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
    /// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
    /// <param name="createObserverStateStorage">The factory for observer state storage with telemetry, if configured.</param>
    /// <param name="eventSequenceFor">Wraps the storage of an event sequence, so the event log of a branch reads through to its origin; the storage is used as it is when omitted.</param>
    public EventStoreNamespaceStorage(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IEventStoreNamespaceDatabase eventStoreNamespaceDatabase,
        IEventTypesStorage eventTypesStorage,
        Json.IExpandoObjectConverter expandoObjectConverter,
        JsonSerializerOptions jsonSerializerOptions,
        ISinks sinks,
        Choreography.Storage.IJobsStorage jobsStorage,
        IOptions<ChronicleOptions> options,
        ILoggerFactory loggerFactory,
        IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
        Func<IEventStoreNamespaceDatabase, IObserverStateStorage>? createObserverStateStorage = null,
        Func<EventSequenceId, IEventSequenceStorage, IEventSequenceStorage>? eventSequenceFor = null)
    {
        _eventSequenceFor = eventSequenceFor;
        _maxBytesPerReadBatch = options.Value.Events.MaxBytesPerReadBatch;
        _occurrences = new(eventStoreNamespaceDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Occurrences).Database);
        _scheduledAppends = new(eventStoreNamespaceDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.ScheduledAppends).Database);
        _eventStore = eventStore;
        _namespace = @namespace;
        _eventStoreNamespaceDatabase = eventStoreNamespaceDatabase;
        _eventTypesStorage = eventTypesStorage;
        _expandoObjectConverter = expandoObjectConverter;
        _jsonSerializerOptions = jsonSerializerOptions;
        _loggerFactory = loggerFactory;

        Changesets = options.Value.Features.ChangesetStorage
                        ? new ChangesetStorage(eventStoreNamespaceDatabase)
                        : new NullChangesetStorage();
        Identities = new IdentityStorage(eventStoreNamespaceDatabase, loggerFactory.CreateLogger<IdentityStorage>());

        // Resolved on first use: with Cratis.Choreography 2.26 resolving the jobs storage of a namespace asks the server
        // which database the namespace has, and constructing namespace storage must not need a server.
        _jobs = new(() => jobsStorage.GetFor(eventStore, @namespace), LazyThreadSafetyMode.ExecutionAndPublication);
        Observers = createObserverStateStorage?.Invoke(eventStoreNamespaceDatabase) ?? new ObserverStateStorage(eventStoreNamespaceDatabase);
        ObserverDefinitionChanges = new(
            new ObserverDefinitionChangeRows<ObserverProgressRecord>(eventStoreNamespaceDatabase),
            new ObserverDefinitionChangeRows<ObserverContinuation>(eventStoreNamespaceDatabase),
            new ObserverDefinitionChangeRows<ObserverRestartPlan>(eventStoreNamespaceDatabase),
            new ObserverDefinitionChangeRows<ObserverJobInventory>(eventStoreNamespaceDatabase));
        AlertIncidents = new Alerts.AlertIncidentsStorage(eventStoreNamespaceDatabase);
        FailedPartitions = new FailedPartitionStorage(eventStoreNamespaceDatabase);
        InFlightEvents = new InFlightEventsStorage(eventStoreNamespaceDatabase);
        ObserverHandledCounts = new ObserverHandledCountsStorage(eventStoreNamespaceDatabase);
        Recommendations = new RecommendationStorage(eventStoreNamespaceDatabase);
        Patterns = new BehaviorPatternStorage(eventStoreNamespaceDatabase);
        Branches = new Branches.BranchCatalogStorage(eventStoreNamespaceDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.Branches));
        BranchTombstones = new Branches.BranchTombstoneStorage(eventStoreNamespaceDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.BranchTombstones));
        ObserverKeyIndexes = new ObserverKeyIndexes(eventStoreNamespaceDatabase);
        Sinks = sinks;
        ReplayContexts = new ReplayContexts(new ReplayContextsStorage(eventStoreNamespaceDatabase));
        ReplayedReadModels = new ReplayedReadModelsStorage(eventStoreNamespaceDatabase);
        EventSeeding = new Seeding.EventSeedingStorage(eventStoreNamespaceDatabase);
        Imports = new Imports.ImportStorage(eventStoreNamespaceDatabase);
        ProjectionFutures = new Projections.ProjectionFuturesStorage(eventStoreNamespaceDatabase, jsonSerializerOptions);
        EventSequenceMutations = new DigestKeyedEventSequenceMutationRegistry(
            eventStore,
            mutationDigestKeys ?? UnavailableEventSequenceMutationDigestKeys.Instance,
            new EventSequenceMutationRegistry(eventStore, @namespace, eventStoreNamespaceDatabase));

        _converter = new EventConverter(
            eventStore,
            @namespace,
            eventTypesStorage,
            Identities,
            expandoObjectConverter);
    }

    /// <inheritdoc/>
    public Chronicle.Storage.Imports.IImportStorage Imports { get; }

    /// <inheritdoc/>
    public Chronicle.Storage.Branches.IBranchCatalogStorage Branches { get; }

    /// <inheritdoc/>
    public Chronicle.Storage.Branches.IBranchTombstoneStorage BranchTombstones { get; }

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IOccurrencesStorage Occurrences => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IScheduleStorage Schedules => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.ScheduledAppends.IScheduledAppendsStorage ScheduledAppends => _scheduledAppends;

    /// <inheritdoc/>
    public IChangesetStorage Changesets { get; }

    /// <inheritdoc/>
    public IIdentityStorage Identities { get; }

    /// <inheritdoc/>
    public IJobStorage Jobs => _jobs.Value.Jobs;

    /// <inheritdoc/>
    public IJobStepStorage JobSteps => _jobs.Value.JobSteps;

    /// <inheritdoc/>
    public IObserverStateStorage Observers { get; }

    /// <inheritdoc/>
    public ObserverDefinitionChangeStorage ObserverDefinitionChanges { get; }

    /// <inheritdoc/>
    public IAlertIncidentsStorage AlertIncidents { get; }

    /// <inheritdoc/>
    public IFailedPartitionsStorage FailedPartitions { get; }

    /// <inheritdoc/>
    public IInFlightEventsStorage InFlightEvents { get; }

    /// <inheritdoc/>
    public IObserverHandledCountsStorage ObserverHandledCounts { get; }

    /// <inheritdoc/>
    public IRecommendationStorage Recommendations { get; }

    /// <inheritdoc/>
    public IBehaviorPatternStorage Patterns { get; }

    /// <inheritdoc/>
    public IObserverKeyIndexes ObserverKeyIndexes { get; }

    /// <inheritdoc/>
    public ISinks Sinks { get; }

    /// <inheritdoc/>
    public IReplayContexts ReplayContexts { get; }

    /// <inheritdoc/>
    public IReplayedReadModelsStorage ReplayedReadModels { get; }

    /// <inheritdoc/>
    public IEventSeedingStorage EventSeeding { get; }

    /// <inheritdoc/>
    public IProjectionFuturesStorage ProjectionFutures { get; }

    /// <inheritdoc/>
    public IEventSequenceMutationRegistry EventSequenceMutations { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// Every event sequence keeps its state as one document keyed by its identifier, so the
    /// collection holding them is the list of sequences the namespace has.
    /// </remarks>
    public async Task<IEnumerable<EventSequenceId>> GetEventSequences()
    {
        // Merge discovery must see registrations before draining, even if the client prefers secondary reads.
        var collection = _eventStoreNamespaceDatabase.GetCollection<EventSequenceState>(WellKnownCollectionNames.EventSequences)
            .WithReadPreference(ReadPreference.Primary);
        var identifiers = await collection.DistinctAsync<string>("_id", FilterDefinition<EventSequenceState>.Empty).ConfigureAwait(false);

        return (await identifiers.ToListAsync().ConfigureAwait(false)).Select(_ => new EventSequenceId(_)).ToArray();
    }

    /// <inheritdoc/>
    public IEventSequenceStorage GetEventSequence(EventSequenceId eventSequenceId)
    {
        if (_eventSequences.TryGetValue(eventSequenceId, out var eventSequenceStorage))
        {
            return eventSequenceStorage;
        }

        var created = new EventSequenceStorage(
            _eventStore,
            _namespace,
            eventSequenceId,
            _eventStoreNamespaceDatabase,
            _converter,
            _eventTypesStorage,
            Identities,
            _expandoObjectConverter,
            _jsonSerializerOptions,
            _loggerFactory.CreateLogger<EventSequenceStorage>(),
            _scheduledAppends)
        {
            MaxBytesPerReadBatch = _maxBytesPerReadBatch
        };
        return _eventSequences[eventSequenceId] = _eventSequenceFor?.Invoke(eventSequenceId, created) ?? created;
    }

    /// <inheritdoc/>
    public IUniqueConstraintsStorage GetUniqueConstraintsStorage(EventSequenceId eventSequenceId)
    {
        if (_uniqueConstraints.TryGetValue(eventSequenceId, out var uniqueConstraintsStorage))
        {
            return uniqueConstraintsStorage;
        }

        return _uniqueConstraints[eventSequenceId] = new UniqueConstraintsStorage(
            _eventStoreNamespaceDatabase,
            eventSequenceId,
            _loggerFactory.CreateLogger<UniqueConstraintsStorage>());
    }

    /// <inheritdoc/>
    public IUniqueEventTypesConstraintsStorage GetUniqueEventTypesConstraints(EventSequenceId eventSequenceId)
    {
        if (_uniqueEventTypesConstraints.TryGetValue(eventSequenceId, out var uniqueEventTypesConstraintsStorage))
        {
            return uniqueEventTypesConstraintsStorage;
        }

        return _uniqueEventTypesConstraints[eventSequenceId] = new UniqueEventTypesConstraintsStorage(_eventStoreNamespaceDatabase, eventSequenceId);
    }

    /// <inheritdoc/>
    public IClosedStreamsConstraintStorage GetClosedStreamsConstraints(EventSequenceId eventSequenceId)
    {
        if (_closedStreamsConstraints.TryGetValue(eventSequenceId, out var closedStreamsStorage))
        {
            return closedStreamsStorage;
        }

        return _closedStreamsConstraints[eventSequenceId] = new ClosedStreamsConstraintStorage(_eventStoreNamespaceDatabase, eventSequenceId);
    }

    /// <inheritdoc/>
    public Task<bool> HasData() => _eventStoreNamespaceDatabase.HasEvents();

    /// <inheritdoc/>
    public Task<bool> HasPersistedState() => _eventStoreNamespaceDatabase.HasAnyCollections();
}
