// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Patterns;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Recommendations;
using Cratis.Chronicle.Storage.Seeding;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReadModelsReplayContexts = Cratis.Chronicle.Storage.ReadModels.ReplayContexts;
using SinksSinks = Cratis.Chronicle.Storage.Sinks.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreNamespaceStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="namespace">The name of the namespace.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
/// <param name="sinkFactories"><see cref="IInstancesOf{T}"/> for getting all <see cref="ISinkFactory"/> instances.</param>
/// <param name="jobsStorage">The <see cref="Choreography.Storage.IJobsStorage"/> resolving jobs storage for an event store namespace.</param>
/// <param name="jsonSerializerOptions">The global <see cref="JsonSerializerOptions"/>.</param>
/// <param name="eventTypesStorage">The event store's shared event type storage.</param>
/// <param name="converter">The schema-aware content converter.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
/// <param name="eventSequenceFor">Wraps the storage of an event sequence, so the event log of a branch reads through to its origin; the storage is used as it is when omitted.</param>
/// <param name="options">The <see cref="ChronicleOptions"/> that say whether changesets are stored; they are not when omitted.</param>
public class EventStoreNamespaceStorage(
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    IDatabase database,
    IInstancesOf<ISinkFactory> sinkFactories,
    Choreography.Storage.IJobsStorage jobsStorage,
    JsonSerializerOptions jsonSerializerOptions,
    Chronicle.Storage.EventTypes.IEventTypesStorage eventTypesStorage,
    Json.IExpandoObjectConverter converter,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
    Func<EventSequenceId, IEventSequenceStorage, IEventSequenceStorage>? eventSequenceFor = null,
    IOptions<ChronicleOptions>? options = null) : IEventStoreNamespaceStorage
{
    readonly Sql.EventStores.Occurrences.OccurrencesStorage<NamespaceDbContext> _occurrences = new(() => database.Namespace(eventStore, @namespace), database);
    readonly Sql.EventStores.ScheduledAppends.ScheduledAppendsStorage<NamespaceDbContext> _scheduledAppends = new(() => database.Namespace(eventStore, @namespace));

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IOccurrencesStorage Occurrences => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IScheduleStorage Schedules => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.ScheduledAppends.IScheduledAppendsStorage ScheduledAppends => _scheduledAppends;

    /// <inheritdoc/>
    public IChangesetStorage Changesets { get; } = options?.Value.Features.ChangesetStorage == true
        ? new Changesets.ChangesetStorage(eventStore, @namespace, database)
        : new NullChangesetStorage();

    /// <inheritdoc/>
    public IIdentityStorage Identities { get; } = new Identities.IdentityStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IEventSequenceMutationRegistry EventSequenceMutations { get; } = new DigestKeyedEventSequenceMutationRegistry(
        eventStore,
        mutationDigestKeys ?? UnavailableEventSequenceMutationDigestKeys.Instance,
        new EventSequences.Mutations.EventSequenceMutationRegistry(eventStore, @namespace, database));

    /// <inheritdoc/>
    public IJobStorage Jobs => jobsStorage.GetFor(eventStore, @namespace).Jobs;

    /// <inheritdoc/>
    public IJobStepStorage JobSteps => jobsStorage.GetFor(eventStore, @namespace).JobSteps;

    /// <inheritdoc/>
    public IObserverStateStorage Observers { get; } = new Observers.ObserverStateStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public ObserverDefinitionChangeStorage ObserverDefinitionChanges { get; } = new(
        new Observers.ObserverDefinitionChangeRows<ObserverProgressRecord>(() => database.Namespace(eventStore, @namespace), database),
        new Observers.ObserverDefinitionChangeRows<ObserverContinuation>(() => database.Namespace(eventStore, @namespace), database),
        new Observers.ObserverDefinitionChangeRows<ObserverRestartPlan>(() => database.Namespace(eventStore, @namespace), database),
        new Observers.ObserverDefinitionChangeRows<ObserverJobInventory>(() => database.Namespace(eventStore, @namespace), database));

    /// <inheritdoc/>
    public IAlertIncidentsStorage AlertIncidents { get; } = new Alerts.AlertIncidentsStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IFailedPartitionsStorage FailedPartitions { get; } = new FailedPartitions.FailedPartitionStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public Chronicle.Storage.Imports.IImportStorage Imports { get; } = new Imports.ImportStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public Chronicle.Storage.Branches.IBranchCatalogStorage Branches { get; } = new Branches.BranchCatalogStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public Chronicle.Storage.Branches.IBranchTombstoneStorage BranchTombstones { get; } = new Branches.BranchTombstoneStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IInFlightEventsStorage InFlightEvents { get; } = new InFlightEvents.InFlightEventsStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IObserverHandledCountsStorage ObserverHandledCounts { get; } = new ObserverHandledCounts.ObserverHandledCountsStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IRecommendationStorage Recommendations { get; } = new Recommendations.RecommendationStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IBehaviorPatternStorage Patterns { get; } = new Patterns.BehaviorPatternStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IObserverKeyIndexes ObserverKeyIndexes { get; } = new ObserverKeyIndexes.ObserverKeyIndexes(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IReplayContexts ReplayContexts { get; } = new ReadModelsReplayContexts(new ReplayContexts.ReplayContextsStorage(eventStore, @namespace, database));

    /// <inheritdoc/>
    public ISinks Sinks { get; } = new SinksSinks(eventStore, @namespace, sinkFactories);

    /// <inheritdoc/>
    public IReplayedReadModelsStorage ReplayedReadModels { get; } = new ReplayedModels.ReplayedModelsStorage(eventStore, @namespace, database);

    /// <inheritdoc/>
    public IEventSeedingStorage EventSeeding { get; } = new Seeding.EventSeedingStorage(eventStore, @namespace, database, jsonSerializerOptions);

    /// <inheritdoc/>
    public IProjectionFuturesStorage ProjectionFutures { get; } = new Projections.ProjectionFuturesStorage(eventStore, @namespace, database, jsonSerializerOptions);

    /// <inheritdoc/>
    /// <remarks>
    /// Every event sequence keeps its state as one row keyed by its identifier, so the table holding
    /// them is the list of sequences the namespace has.
    /// </remarks>
    public async Task<IEnumerable<EventSequenceId>> GetEventSequences()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var identifiers = await scope.DbContext.EventSequences
            .Select(_ => _.EventSequenceId)
            .Distinct()
            .ToListAsync();

        return identifiers.Select(_ => new EventSequenceId(_)).ToArray();
    }

    /// <inheritdoc/>
    public IEventSequenceStorage GetEventSequence(EventSequenceId eventSequenceId)
    {
        var created = new EventSequences.EventSequenceStorage(
            eventStore,
            @namespace,
            eventSequenceId,
            database,
            Identities, // Use existing Identities property
            NullLogger<EventSequences.EventSequenceStorage>.Instance,
            eventTypesStorage,
            converter);
        return eventSequenceFor?.Invoke(eventSequenceId, created) ?? created;
    }

    /// <inheritdoc/>
    public IUniqueConstraintsStorage GetUniqueConstraintsStorage(EventSequenceId eventSequenceId) => new UniqueConstraints.UniqueConstraintsStorage(eventStore, @namespace, eventSequenceId, database);

    /// <inheritdoc/>
    public IUniqueEventTypesConstraintsStorage GetUniqueEventTypesConstraints(EventSequenceId eventSequenceId) => new UniqueEventTypesConstraints.UniqueEventTypesConstraintsStorage(eventStore, @namespace, eventSequenceId, database);

    /// <inheritdoc/>
    public IClosedStreamsConstraintStorage GetClosedStreamsConstraints(EventSequenceId eventSequenceId) => new ClosedStreams.ClosedStreamsConstraintStorage(eventStore, @namespace, eventSequenceId, database);

    /// <inheritdoc/>
    public Task<bool> HasData() => database.NamespaceHasEvents(eventStore, @namespace);

    /// <inheritdoc/>
    /// <remarks>Preserves the conservative namespace-use check for recovery independently of event presence.</remarks>
    public async Task<bool> HasPersistedState()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        return await scope.DbContext.EventSequences.AnyAsync() ||
            await scope.DbContext.Set<Sql.EventStores.Occurrences.OccurrenceEntry>().AnyAsync() ||
            await scope.DbContext.Set<Sql.EventStores.Occurrences.ScheduleCursorEntry>().AnyAsync() ||
            await scope.DbContext.Set<Sql.EventStores.Occurrences.EffectReceiptEntry>().AnyAsync() ||
            await scope.DbContext.Set<Sql.EventStores.ScheduledAppends.ScheduledAppendEntry>().AnyAsync();
    }

    /// <inheritdoc/>
    public Task PrepareJobsStorage() => database is Database sql ? sql.PrepareJobsStorage(eventStore, @namespace) : Task.CompletedTask;

    /// <inheritdoc/>
    public async Task PrepareBranchStorage()
    {
        // Opening the namespace creates a rehearsal's own database, or a branch's suffixed tables, with main's migrations.
        await using (await database.Namespace(eventStore, @namespace))
        {
        }

        await PrepareJobsStorage();
    }
}
