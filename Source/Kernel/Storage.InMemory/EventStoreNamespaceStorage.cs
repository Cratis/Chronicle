// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Alerts;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.InMemory.Changes;
using Cratis.Chronicle.Storage.InMemory.Events.Constraints;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Chronicle.Storage.InMemory.EventSequences.Mutations;
using Cratis.Chronicle.Storage.InMemory.Identities;
using Cratis.Chronicle.Storage.InMemory.Keys;
using Cratis.Chronicle.Storage.InMemory.Observation;
using Cratis.Chronicle.Storage.InMemory.Patterns;
using Cratis.Chronicle.Storage.InMemory.Projections;
using Cratis.Chronicle.Storage.InMemory.Recommendations;
using Cratis.Chronicle.Storage.InMemory.Seeding;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Patterns;
using Cratis.Chronicle.Storage.Projections;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Recommendations;
using Cratis.Chronicle.Storage.Seeding;
using Cratis.Chronicle.Storage.Sinks;
using InMemoryReadModels = Cratis.Chronicle.Storage.InMemory.ReadModels;

namespace Cratis.Chronicle.Storage.InMemory;

/// <summary>
/// Represents an in-memory implementation of <see cref="IEventStoreNamespaceStorage"/>.
/// </summary>
/// <param name="eventStore">The <see cref="EventStoreName"/> the storage serves.</param>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the storage serves.</param>
/// <param name="jobsStorage">The <see cref="IJobsStorage"/> resolving jobs storage for a scope and namespace.</param>
/// <param name="sinks">The <see cref="ISinks"/> for the namespace.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
/// <param name="eventSequenceFor">Wraps the storage of an event sequence, so the event log of a branch reads through to its origin; the storage is used as it is when omitted.</param>
public sealed class EventStoreNamespaceStorage(
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    IJobsStorage jobsStorage,
    ISinks sinks,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
    Func<EventSequenceId, IEventSequenceStorage, IEventSequenceStorage>? eventSequenceFor = null) : IEventStoreNamespaceStorage
{
    readonly ConcurrentDictionary<EventSequenceId, IEventSequenceStorage> _readEventSequences = new();
    readonly Occurrences.OccurrencesStorage _occurrences = new();
    readonly Occurrences.EffectReceiptState _effectReceipts = new();
    readonly ScheduledAppends.ScheduledAppendsStorage _scheduledAppends = new();
    readonly IJobsStorage _jobsStorage = jobsStorage;

    readonly ConcurrentDictionary<EventSequenceId, EventSequenceStorage> _eventSequences = new();
    readonly ConcurrentDictionary<EventSequenceId, IUniqueConstraintsStorage> _uniqueConstraints = new();
    readonly ConcurrentDictionary<EventSequenceId, IUniqueEventTypesConstraintsStorage> _uniqueEventTypesConstraints = new();
    readonly ConcurrentDictionary<EventSequenceId, IClosedStreamsConstraintStorage> _closedStreamsConstraints = new();
    readonly EventSequenceMutationRegistryState _eventSequenceMutationState = new();

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IOccurrencesStorage Occurrences => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IScheduleStorage Schedules => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.ScheduledAppends.IScheduledAppendsStorage ScheduledAppends => _scheduledAppends;

    /// <inheritdoc/>
    public Chronicle.Storage.Imports.IImportStorage Imports { get; } = new Imports.ImportStorage();

    /// <inheritdoc/>
    public Chronicle.Storage.Branches.IBranchCatalogStorage Branches { get; } = new Branches.BranchCatalogStorage();

    /// <inheritdoc/>
    public Chronicle.Storage.Branches.IBranchTombstoneStorage BranchTombstones { get; } = new Branches.BranchTombstoneStorage();

    /// <inheritdoc/>
    public IChangesetStorage Changesets { get; } = new ChangesetStorage();

    /// <inheritdoc/>
    public IIdentityStorage Identities { get; } = new IdentityStorage();

    /// <inheritdoc/>
    public IJobStorage Jobs => _jobsStorage.GetFor(eventStore, @namespace).Jobs;

    /// <inheritdoc/>
    public IJobStepStorage JobSteps => _jobsStorage.GetFor(eventStore, @namespace).JobSteps;

    /// <inheritdoc/>
    public IObserverStateStorage Observers { get; } = new ObserverStateStorage();

    /// <inheritdoc/>
    public ObserverDefinitionChangeStorage ObserverDefinitionChanges { get; } = new(
        new ObserverDefinitionChangeRows<ObserverProgressRecord>(),
        new ObserverDefinitionChangeRows<ObserverContinuation>(),
        new ObserverDefinitionChangeRows<ObserverRestartPlan>(),
        new ObserverDefinitionChangeRows<ObserverJobInventory>());

    /// <inheritdoc/>
    public IAlertIncidentsStorage AlertIncidents { get; } = new Alerts.AlertIncidentsStorage();

    /// <inheritdoc/>
    public IFailedPartitionsStorage FailedPartitions { get; } = new FailedPartitionStorage();

    /// <inheritdoc/>
    public IInFlightEventsStorage InFlightEvents { get; } = new InFlightEventsStorage();

    /// <inheritdoc/>
    public IObserverHandledCountsStorage ObserverHandledCounts { get; } = new ObserverHandledCountsStorage();

    /// <inheritdoc/>
    public IRecommendationStorage Recommendations { get; } = new RecommendationStorage();

    /// <inheritdoc/>
    public IBehaviorPatternStorage Patterns { get; } = new BehaviorPatternStorage();

    /// <inheritdoc/>
    public IObserverKeyIndexes ObserverKeyIndexes => new ObserverKeyIndexes(GetConcreteEventSequence);

    /// <inheritdoc/>
    public ISinks Sinks { get; } = sinks;

    /// <inheritdoc/>
    public IReplayContexts ReplayContexts { get; } = new InMemoryReadModels.ReplayContexts();

    /// <inheritdoc/>
    public IReplayedReadModelsStorage ReplayedReadModels { get; } = new InMemoryReadModels.ReplayedReadModelsStorage();

    /// <inheritdoc/>
    public IEventSeedingStorage EventSeeding { get; } = new EventSeedingStorage();

    /// <inheritdoc/>
    public IProjectionFuturesStorage ProjectionFutures { get; } = new ProjectionFuturesStorage();

    /// <inheritdoc/>
    public IEventSequenceMutationRegistry EventSequenceMutations => new DigestKeyedEventSequenceMutationRegistry(
        eventStore,
        mutationDigestKeys ?? UnavailableEventSequenceMutationDigestKeys.Instance,
        new EventSequenceMutationRegistry(eventStore, @namespace, _eventSequenceMutationState));

    /// <inheritdoc/>
    /// <remarks>
    /// A sequence exists here from the moment something asks for it, which is the in-memory
    /// equivalent of it having state written for it.
    /// </remarks>
    public Task<IEnumerable<EventSequenceId>> GetEventSequences() =>
        Task.FromResult<IEnumerable<EventSequenceId>>([.. _eventSequences.Keys]);

    /// <inheritdoc/>
    public IEventSequenceStorage GetEventSequence(EventSequenceId eventSequenceId) =>
        eventSequenceFor is null
            ? GetConcreteEventSequence(eventSequenceId)
            : _readEventSequences.GetOrAdd(eventSequenceId, static (id, state) => state.EventSequenceFor(id, state.Storage.GetConcreteEventSequence(id)), (EventSequenceFor: eventSequenceFor, Storage: this));

    /// <inheritdoc/>
    public IUniqueConstraintsStorage GetUniqueConstraintsStorage(EventSequenceId eventSequenceId) =>
        _uniqueConstraints.GetOrAdd(eventSequenceId, _ => new UniqueConstraintsStorage());

    /// <inheritdoc/>
    public IUniqueEventTypesConstraintsStorage GetUniqueEventTypesConstraints(EventSequenceId eventSequenceId)
    {
        if (_uniqueEventTypesConstraints.TryGetValue(eventSequenceId, out var existing))
        {
            return existing;
        }

        var created = new UniqueEventTypesConstraintsStorage(GetConcreteEventSequence(eventSequenceId));
        return _uniqueEventTypesConstraints.GetOrAdd(eventSequenceId, created);
    }

    /// <inheritdoc/>
    public IClosedStreamsConstraintStorage GetClosedStreamsConstraints(EventSequenceId eventSequenceId) =>
        _closedStreamsConstraints.GetOrAdd(eventSequenceId, _ => new ClosedStreamsConstraintStorage());

    /// <inheritdoc/>
    public Task<bool> HasData() => Task.FromResult(_eventSequences.Values.Any(_ => _.HasEvents));

    /// <inheritdoc/>
    /// <remarks>
    /// There is no physical database to materialize in memory, so this conservatively checks sequence handles,
    /// occurrence state, and persisted observers independently of event presence.
    /// </remarks>
    public async Task<bool> HasPersistedState()
    {
        if (!_eventSequences.IsEmpty || _occurrences.HasData)
        {
            return true;
        }

        return (await Observers.GetAll()).Any();
    }

    /// <summary>
    /// Forgets an event sequence and its constraint state, so its memory can be reclaimed.
    /// </summary>
    /// <param name="eventSequenceId">The sequence to forget.</param>
    /// <remarks>
    /// For hosts that create short-lived sequences in a long-lived store, such as test harnesses folding scratch input.
    /// Asking for the sequence again afterwards starts an empty one.
    /// </remarks>
    internal void RemoveEventSequence(EventSequenceId eventSequenceId)
    {
        _eventSequences.TryRemove(eventSequenceId, out _);
        _uniqueConstraints.TryRemove(eventSequenceId, out _);
        _uniqueEventTypesConstraints.TryRemove(eventSequenceId, out _);
        _closedStreamsConstraints.TryRemove(eventSequenceId, out _);
    }

    EventSequenceStorage GetConcreteEventSequence(EventSequenceId eventSequenceId)
    {
        if (_eventSequences.TryGetValue(eventSequenceId, out var existing))
        {
            return existing;
        }

        var created = new EventSequenceStorage(eventStore, @namespace, eventSequenceId, Identities, _effectReceipts, _scheduledAppends);
        return _eventSequences.GetOrAdd(eventSequenceId, created);
    }
}
