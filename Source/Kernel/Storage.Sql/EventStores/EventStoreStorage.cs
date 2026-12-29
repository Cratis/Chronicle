// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Captures;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences.Mutations;
using Cratis.Chronicle.Storage.EventSources;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ExternalServices;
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
using Cratis.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.EventStores;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreStorage"/> for a specific event store.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
/// <param name="sinkFactories"><see cref="IInstancesOf{T}"/> for getting all <see cref="ISinkFactory"/> instances.</param>
/// <param name="jobsStorage">The <see cref="Cratis.Choreography.Storage.IJobsStorage"/> resolving jobs storage for an event store namespace.</param>
/// <param name="jsonSerializerOptions">The global <see cref="JsonSerializerOptions"/>.</param>
/// <param name="converter">The schema-aware content converter.</param>
/// <param name="loggerFactory">Optional <see cref="ILoggerFactory"/> used for logging inside the storages.</param>
/// <param name="mutationDigestKeys">The source of mutation digest keys; without one, every mutation fails closed.</param>
/// <param name="options">The <see cref="ChronicleOptions"/> that say whether changesets are stored; they are not when omitted.</param>
public class EventStoreStorage(
    EventStoreName eventStore,
    IDatabase database,
    IInstancesOf<ISinkFactory> sinkFactories,
    Cratis.Choreography.Storage.IJobsStorage jobsStorage,
    JsonSerializerOptions jsonSerializerOptions,
    Json.IExpandoObjectConverter converter,
    ILoggerFactory? loggerFactory = null,
    IEventSequenceMutationDigestKeys? mutationDigestKeys = null,
    IOptions<ChronicleOptions>? options = null) : IEventStoreStorage, IHaveNamespaceIncarnations
{
    readonly Occurrences.OccurrencesStorage<EventStoreDbContext> _occurrences = new(() => database.EventStore(eventStore), database);

    /// <inheritdoc/>
    public Chronicle.Storage.Generations.IGenerationInitializationStorage GenerationInitialization { get; } = new Generations.GenerationInitializationStorage(() => database.EventStore(eventStore));

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.ITriggerDefinitionsStorage TriggerDefinitions { get; } = new Occurrences.TriggerDefinitionsStorage(() => database.EventStore(eventStore), database);

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IOccurrencesStorage Occurrences => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.ILifecycleFanOutStorage LifecycleFanOut { get; } = new Occurrences.LifecycleFanOutStorage(() => database.EventStore(eventStore), database);

    /// <inheritdoc/>
    public Chronicle.Storage.Occurrences.IScheduleStorage Schedules => _occurrences;

    /// <inheritdoc/>
    public Chronicle.Storage.Generations.IGenerationFloorStorage GenerationFloor { get; } = new Generations.GenerationFloorStorage(() => database.EventStore(eventStore));

    /// <inheritdoc/>
    public IUniqueConstraintEncodingStorage UniqueConstraintEncoding { get; } = new Constraints.UniqueConstraintEncodingStorage(() => database.EventStore(eventStore));

    /// <inheritdoc/>
    public EventStoreName EventStore { get; } = eventStore.Value;

    /// <inheritdoc/>
    public INamespaceStorage Namespaces { get; } = new Namespaces.NamespaceStorage(eventStore, database, new Namespaces.NamespaceLifecycleStorage(() => database.EventStore(eventStore)));

    /// <inheritdoc/>
    public INamespaceLifecycleStorage NamespaceLifecycles { get; } = new Namespaces.NamespaceLifecycleStorage(() => database.EventStore(eventStore));

    /// <inheritdoc/>
    public IEventTypesStorage EventTypes { get; } = new EventTypeRegistry(new EventTypes.EventTypesStorage(eventStore, database, loggerFactory?.CreateLogger<EventTypes.EventTypesStorage>() ?? NullLogger<EventTypes.EventTypesStorage>.Instance));

    /// <inheritdoc/>
    public IEventSourcesStorage EventSources { get; } = new EventSources.EventSourcesStorage(eventStore, database);

    /// <inheritdoc/>
    public IConstraintsStorage Constraints { get; } = new Constraints.ConstraintsStorage(eventStore, database);

    /// <inheritdoc/>
    public IObserverDefinitionsStorage Observers { get; } = new ObserverDefinitionRegistry(new Observers.ObserverDefinitionsStorage(eventStore, database));

    /// <inheritdoc/>
    public IReactorDefinitionsStorage Reactors { get; } = new Reactors.ReactorDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public IReducerDefinitionsStorage Reducers { get; } = new Reducers.ReducerDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public IProjectionDefinitionsStorage Projections { get; } = new Projections.ProjectionDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public IProjectionDefinitionHistoryStorage ProjectionDefinitionHistory { get; } = new Projections.ProjectionDefinitionHistoryStorage(eventStore, database);

    /// <inheritdoc/>
    public IWebhookDefinitionsStorage Webhooks { get; } = new Webhooks.WebhookDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public IWebhookSigningKeysStorage WebhookSigningKeys { get; } = new Webhooks.WebhookSigningKeysStorage(eventStore, database);

    /// <inheritdoc/>
    public IExternalServiceDefinitionsStorage ExternalServices { get; } = new ExternalServices.ExternalServiceDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public ISequenceQueryStorage SequenceQueries { get; } = new SequenceQueries.SequenceQueryStorage(eventStore, database);

    /// <inheritdoc/>
    public IConstraintReindexObligationStorage ConstraintReindexObligations { get; } = new Constraints.ConstraintReindexObligationStorage(eventStore, database);

    /// <inheritdoc/>
    public Chronicle.Storage.Registrations.IRegistrationIntentStorage RegistrationIntents { get; } = new Registrations.RegistrationIntentStorage(eventStore, database);

    /// <inheritdoc/>
    public ICapturesStorage Captures { get; } = new Captures.CapturesStorage(eventStore, database);

    /// <inheritdoc/>
    public IReadModelDefinitionsStorage ReadModels { get; } = new ReadModels.ReadModelDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public IEventStoreSubscriptionDefinitionsStorage EventStoreSubscriptions { get; } = new EventStoreSubscriptions.EventStoreSubscriptionDefinitionsStorage(eventStore, database);

    /// <inheritdoc/>
    public IEventSeedingStorage EventSeeding { get; } = new Seeding.EventSeedingStorage(eventStore, database, jsonSerializerOptions);

    /// <inheritdoc/>
    public Task DropNamespaceForIncarnation(NamespaceLifecycle removal) => database is Database sql
        ? sql.DropNamespace(eventStore, removal, NamespaceLifecycles)
        : Task.CompletedTask;

    /// <inheritdoc/>
    public Task ForgetNamespace(EventStoreNamespaceName @namespace) => database is Database sql
        ? sql.ForgetNamespace(eventStore, @namespace)
        : Task.CompletedTask;

    /// <inheritdoc/>
    public Task<bool> NamespaceDataRemains(EventStoreNamespaceName @namespace) => database is Database sql
        ? sql.NamespaceDatabaseExists(eventStore, @namespace)
        : Task.FromResult(false);

    /// <inheritdoc/>
    public Task<bool> NamespaceDataRemains(NamespaceLifecycle removal) => database is Database sql
        ? sql.NamespaceDatabaseExists(eventStore, removal)
        : Task.FromResult(false);

    /// <inheritdoc/>
    public async Task<bool> IsInitialized()
    {
        await using var scope = await database.EventStore(eventStore);
        return await scope.DbContext.EventStoreInitialization.AnyAsync(row => row.Id == 1);
    }

    /// <inheritdoc/>
    public async Task MarkInitialized()
    {
        await using var scope = await database.EventStore(eventStore);
        await scope.DbContext.EventStoreInitialization.Upsert(new EventStoreInitialization { Id = 1 });
    }

    /// <inheritdoc/>
    public async Task<bool> AreObserversInitialized()
    {
        await using var scope = await database.EventStore(eventStore);
        return await scope.DbContext.EventStoreInitialization.AnyAsync(row => row.Id == 2);
    }

    /// <inheritdoc/>
    public async Task MarkObserversInitialized()
    {
        await using var scope = await database.EventStore(eventStore);
        await scope.DbContext.EventStoreInitialization.Upsert(new EventStoreInitialization { Id = 2 });
    }

    /// <inheritdoc/>
    public async Task<bool> IsSinkProvenanceInventoryComplete()
    {
        await using var scope = await database.EventStore(eventStore);
        return await scope.DbContext.EventStoreInitialization.AnyAsync(row => row.Id == 3);
    }

    /// <inheritdoc/>
    public async Task MarkSinkProvenanceInventoryComplete()
    {
        await using var scope = await database.EventStore(eventStore);
        await scope.DbContext.EventStoreInitialization.Upsert(new EventStoreInitialization { Id = 3 });
    }

    /// <inheritdoc/>
    public Task<string?> GetNamespaceDatabaseName(EventStoreNamespaceName @namespace, bool requireRemovable = false) => database is Database sql
        ? sql.GetNamespaceDatabaseName(eventStore, @namespace, requireRemovable)
        : throw new NotSupportedException();

    /// <inheritdoc/>
    public async Task<bool> HasOwnNamespaceData(EventStoreNamespaceName @namespace)
    {
        await using var scope = await database.ExistingNamespace(eventStore, @namespace);
        return scope is not null;
    }

    /// <inheritdoc/>
    public IEventStoreNamespaceStorage GetNamespace(EventStoreNamespaceName @namespace)
        => new Namespaces.EventStoreNamespaceStorage(
            eventStore,
            @namespace,
            database,
            sinkFactories,
            jobsStorage,
            jsonSerializerOptions,
            EventTypes,
            converter,
            mutationDigestKeys,
            (eventSequenceId, eventSequence) => Chronicle.Storage.EventSequences.Branches.BranchEventSequences.For(@namespace, eventSequenceId, eventSequence, () => this),
            options);

    /// <inheritdoc/>
    public INamespaceMarkerStorage GetNamespaceMarker(EventStoreNamespaceName @namespace) =>
        new Namespaces.NamespaceMarkerStorage(() => database.Namespace(eventStore, @namespace));
}
