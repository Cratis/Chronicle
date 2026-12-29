// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Captures;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.EventSources;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ExternalServices;
using Cratis.Chronicle.Storage.InMemory.Captures;
using Cratis.Chronicle.Storage.InMemory.Events.Constraints;
using Cratis.Chronicle.Storage.InMemory.Events.EventTypes;
using Cratis.Chronicle.Storage.InMemory.EventSources;
using Cratis.Chronicle.Storage.InMemory.ExternalServices;
using Cratis.Chronicle.Storage.InMemory.Namespaces;
using Cratis.Chronicle.Storage.InMemory.Observation;
using Cratis.Chronicle.Storage.InMemory.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Storage.InMemory.Observation.Reactors;
using Cratis.Chronicle.Storage.InMemory.Observation.Reducers;
using Cratis.Chronicle.Storage.InMemory.Observation.Webhooks;
using Cratis.Chronicle.Storage.InMemory.Projections;
using Cratis.Chronicle.Storage.InMemory.ReadModels;
using Cratis.Chronicle.Storage.InMemory.Seeding;
using Cratis.Chronicle.Storage.InMemory.SequenceQueries;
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

namespace Cratis.Chronicle.Storage.InMemory;

/// <summary>
/// Represents an in-memory implementation of <see cref="IEventStoreStorage"/>.
/// </summary>
/// <param name="eventStore">The <see cref="EventStoreName"/> the storage is for.</param>
/// <param name="sinksFactory">Factory delegate that creates <see cref="ISinks"/> for a namespace.</param>
/// <param name="jobsStorage">The <see cref="Cratis.Choreography.Storage.IJobsStorage"/> resolving jobs storage for a scope and namespace.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
public sealed class EventStoreStorage(
    EventStoreName eventStore,
    SinksFactory sinksFactory,
    Cratis.Choreography.Storage.IJobsStorage jobsStorage,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null) : IEventStoreStorage
{
    readonly ConcurrentDictionary<EventStoreNamespaceName, IEventStoreNamespaceStorage> _namespaces = new();
    readonly Occurrences.OccurrencesStorage _occurrences = new();
    bool _initialized;
    bool _observersInitialized;
    bool _sinkProvenanceInventoryComplete;

    /// <summary>
    /// Initializes a store with an event-types storage factory for in-process composition.
    /// </summary>
    /// <param name="eventStore">The event store name.</param>
    /// <param name="sinksFactory">The sinks factory.</param>
    /// <param name="jobsStorage">The jobs storage.</param>
    /// <param name="eventTypesFactory">The event-types storage factory.</param>
    /// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
    internal EventStoreStorage(
        EventStoreName eventStore,
        SinksFactory sinksFactory,
        Cratis.Choreography.Storage.IJobsStorage jobsStorage,
        Func<EventStoreName, IEventTypesStorage> eventTypesFactory,
        IEventSequenceMutationDigestKeys? mutationDigestKeys)
        : this(eventStore, sinksFactory, jobsStorage, mutationDigestKeys)
    {
        EventTypes = eventTypesFactory(eventStore);
    }

    /// <inheritdoc/>
    public Chronicle.Storage.Generations.IGenerationInitializationStorage GenerationInitialization { get; internal set; } = new Generations.GenerationInitializationStorage();

    /// <inheritdoc/>
    public IConstraintReindexObligationStorage ConstraintReindexObligations { get; } = new ConstraintReindexObligationStorage();

    /// <inheritdoc/>
    public Chronicle.Storage.Registrations.IRegistrationIntentStorage RegistrationIntents { get; } = new Registrations.RegistrationIntentStorage();

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.ITriggerDefinitionsStorage TriggerDefinitions { get; } = new Occurrences.TriggerDefinitionsStorage();

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.ILifecycleFanOutStorage LifecycleFanOut { get; } = new Occurrences.LifecycleFanOutStorage();

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IOccurrencesStorage Occurrences => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IScheduleStorage Schedules => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Generations.IGenerationFloorStorage GenerationFloor { get; internal set; } = new Generations.GenerationFloorStorage();

    /// <inheritdoc/>
    public EventStoreName EventStore { get; } = eventStore;

    /// <inheritdoc/>
    public INamespaceStorage Namespaces { get; } = new NamespaceStorage();

    /// <inheritdoc/>
    public IEventTypesStorage EventTypes { get; } = new EventTypeRegistry(new EventTypesStorage(eventStore));

    /// <inheritdoc/>
    public IEventSourcesStorage EventSources { get; } = new EventSourcesStorage();

    /// <inheritdoc/>
    public IConstraintsStorage Constraints { get; } = new ConstraintsStorage();

    /// <inheritdoc/>
    public IUniqueConstraintEncodingStorage UniqueConstraintEncoding { get; } = new UniqueConstraintEncodingStorage();

    /// <inheritdoc/>
    public IObserverDefinitionsStorage Observers { get; } = new ObserverDefinitionRegistry(new ObserverDefinitionsStorage());

    /// <inheritdoc/>
    public IReactorDefinitionsStorage Reactors { get; } = new ReactorDefinitionsStorage();

    /// <inheritdoc/>
    public IReducerDefinitionsStorage Reducers { get; } = new ReducerDefinitionsStorage();

    /// <inheritdoc/>
    public IProjectionDefinitionsStorage Projections { get; } = new ProjectionDefinitionsStorage();

    /// <inheritdoc/>
    public IProjectionDefinitionHistoryStorage ProjectionDefinitionHistory { get; } = new ProjectionDefinitionHistoryStorage();

    /// <inheritdoc/>
    public IWebhookDefinitionsStorage Webhooks { get; } = new WebhookDefinitionsStorage();

    /// <inheritdoc/>
    public IWebhookSigningKeysStorage WebhookSigningKeys { get; } = new WebhookSigningKeysStorage();

    /// <inheritdoc/>
    public IEventStoreSubscriptionDefinitionsStorage EventStoreSubscriptions { get; } = new EventStoreSubscriptionDefinitionsStorage();

    /// <inheritdoc/>
    public IExternalServiceDefinitionsStorage ExternalServices { get; } = new ExternalServiceDefinitionsStorage();

    /// <inheritdoc/>
    public ISequenceQueryStorage SequenceQueries { get; } = new SequenceQueryStorage();

    /// <inheritdoc/>
    public ICapturesStorage Captures { get; } = new CapturesStorage();

    /// <inheritdoc/>
    public IReadModelDefinitionsStorage ReadModels { get; } = new ReadModelDefinitionsStorage();

    /// <inheritdoc/>
    public IEventSeedingStorage EventSeeding { get; } = new EventSeedingStorage();

    /// <inheritdoc/>
    public Task<bool> IsInitialized() => Task.FromResult(_initialized);

    /// <inheritdoc/>
    public Task<bool> AreObserversInitialized() => Task.FromResult(_observersInitialized);

    /// <inheritdoc/>
    public Task MarkObserversInitialized()
    {
        _observersInitialized = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task MarkInitialized()
    {
        _initialized = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> IsSinkProvenanceInventoryComplete() => Task.FromResult(_sinkProvenanceInventoryComplete);

    /// <inheritdoc/>
    public Task MarkSinkProvenanceInventoryComplete()
    {
        _sinkProvenanceInventoryComplete = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> HasOwnNamespaceData(EventStoreNamespaceName @namespace) => Task.FromResult(_namespaces.ContainsKey(@namespace));

    /// <inheritdoc/>
    public Task<string?> GetNamespaceDatabaseName(EventStoreNamespaceName @namespace, bool requireRemovable = false) => Task.FromResult<string?>(@namespace.Value);

    /// <inheritdoc/>
    public Task DropNamespace(EventStoreNamespaceName @namespace)
    {
        _namespaces.TryRemove(@namespace, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> NamespaceDataRemains(EventStoreNamespaceName @namespace) => HasOwnNamespaceData(@namespace);

    /// <inheritdoc/>
    public IEventStoreNamespaceStorage GetNamespace(EventStoreNamespaceName @namespace)
    {
        if (_namespaces.TryGetValue(@namespace, out var existing))
        {
            return existing;
        }

        var created = new EventStoreNamespaceStorage(
            EventStore,
            @namespace,
            jobsStorage,
            sinksFactory(@namespace),
            mutationDigestKeys,
            (eventSequenceId, eventSequence) => Chronicle.Storage.EventSequences.Branches.BranchEventSequences.For(@namespace, eventSequenceId, eventSequence, () => this));
        return _namespaces.GetOrAdd(@namespace, created);
    }
}
