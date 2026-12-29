// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Captures;
using Cratis.Chronicle.Storage.Events.Constraints;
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

namespace Cratis.Chronicle.Storage;

/// <summary>
/// Defines the shared storage for an event store.
/// </summary>
public interface IEventStoreStorage
{
    /// <summary>
    /// Gets durable generation initialization evidence.
    /// </summary>
    Generations.IGenerationInitializationStorage GenerationInitialization { get; }

    /// <summary>Gets the durable generation compatibility floor.</summary>
    Generations.IGenerationFloorStorage GenerationFloor { get; }

    /// <summary>
    /// Gets the durable lifecycle fan-out intents for this event store.
    /// </summary>
    /// <exception cref="Occurrences.OccurrencesStorageNotSupported">The provider has not implemented lifecycle intents.</exception>
    Occurrences.ILifecycleFanOutStorage LifecycleFanOut => throw new Occurrences.OccurrencesStorageNotSupported();

    /// <summary>
    /// Gets the payload contracts registered for application and lifecycle triggers.
    /// </summary>
    /// <exception cref="Occurrences.OccurrencesStorageNotSupported">The custom provider has not implemented trigger definition storage.</exception>
    Occurrences.ITriggerDefinitionsStorage TriggerDefinitions => throw new Occurrences.OccurrencesStorageNotSupported();

    /// <summary>
    /// Gets application-scoped occurrences, separately from every namespace's queue.
    /// </summary>
    /// <exception cref="Occurrences.OccurrencesStorageNotSupported">The custom provider has not implemented occurrence storage.</exception>
    Occurrences.IOccurrencesStorage Occurrences => throw new Occurrences.OccurrencesStorageNotSupported();

    /// <summary>
    /// Gets event-store definitions and application-scoped schedule cursors.
    /// </summary>
    /// <exception cref="Occurrences.OccurrencesStorageNotSupported">The custom provider has not implemented schedule storage.</exception>
    Occurrences.IScheduleStorage Schedules => throw new Occurrences.OccurrencesStorageNotSupported();

    /// <summary>
    /// Gets the <see cref="Registrations.IRegistrationIntentStorage"/> for the event store.
    /// </summary>
    Registrations.IRegistrationIntentStorage RegistrationIntents { get; }

    /// <summary>
    /// Gets the event store the storage represents.
    /// </summary>
    EventStoreName EventStore { get; }

    /// <summary>
    /// Gets the <see cref="INamespaceStorage"/> for the event store.
    /// </summary>
    INamespaceStorage Namespaces { get; }

    /// <summary>
    /// Gets the <see cref="IEventTypesStorage"/> for the event store.
    /// </summary>
    IEventTypesStorage EventTypes { get; }

    /// <summary>
    /// Gets the <see cref="IEventSourcesStorage"/> for registered event source definitions.
    /// </summary>
    IEventSourcesStorage EventSources { get; }

    /// <summary>
    /// Gets the <see cref="IUniqueConstraintsStorage"/> for the event store.
    /// </summary>
    IConstraintsStorage Constraints { get; }

    /// <summary>
    /// Gets the storage of the constraint index rebuilds the event store owes.
    /// </summary>
    /// <remarks>
    /// The default keeps nothing. With a provider that does not implement this storage, a rebuild that is required when a
    /// constraint is registered can still be lost if the kernel stops, or fails to start it, before it has been stored.
    /// </remarks>
    IConstraintReindexObligationStorage ConstraintReindexObligations => NoConstraintReindexObligations.Instance;

    /// <summary>
    /// Gets the event-store-level unique-constraint encoding key storage, shared by all namespaces.
    /// </summary>
    /// <exception cref="UniqueConstraintEncodingStorageNotSupported">The provider has not implemented encoding-key storage.</exception>
    IUniqueConstraintEncodingStorage UniqueConstraintEncoding => throw new UniqueConstraintEncodingStorageNotSupported();

    /// <summary>
    /// Gets the <see cref="IObserverDefinitionsStorage"/> for the event store.
    /// </summary>
    IObserverDefinitionsStorage Observers { get; }

    /// <summary>
    /// Gets the <see cref="IReactorDefinitionsStorage"/> for the event store.
    /// </summary>
    IReactorDefinitionsStorage Reactors { get; }

    /// <summary>
    /// Gets the <see cref="IReducerDefinitionsStorage"/> for the event store.
    /// </summary>
    IReducerDefinitionsStorage Reducers { get; }

    /// <summary>
    /// Gets the <see cref="IProjectionDefinitionsStorage"/> for the event store.
    /// </summary>
    IProjectionDefinitionsStorage Projections { get; }

    /// <summary>
    /// Gets the inert projection definition history for the event store.
    /// </summary>
    IProjectionDefinitionHistoryStorage ProjectionDefinitionHistory { get; }

    /// <summary>
    /// Gets the <see cref="IWebhookDefinitionsStorage"/> for the event store.
    /// </summary>
    IWebhookDefinitionsStorage Webhooks { get; }

    /// <summary>
    /// Gets the <see cref="IWebhookSigningKeysStorage"/> for the event store.
    /// </summary>
    IWebhookSigningKeysStorage WebhookSigningKeys { get; }

    /// <summary>
    /// Gets the <see cref="IExternalServiceDefinitionsStorage"/> for the event store.
    /// </summary>
    IExternalServiceDefinitionsStorage ExternalServices { get; }

    /// <summary>
    /// Gets the <see cref="ISequenceQueryStorage"/> for the event store.
    /// </summary>
    ISequenceQueryStorage SequenceQueries { get; }

    /// <summary>
    /// Gets the <see cref="ICapturesStorage"/> for the event store.
    /// </summary>
    ICapturesStorage Captures { get; }

    /// <summary>
    /// Gets the <see cref="IEventStoreSubscriptionDefinitionsStorage"/> for the event store.
    /// </summary>
    IEventStoreSubscriptionDefinitionsStorage EventStoreSubscriptions { get; }

    /// <summary>
    /// Gets the <see cref="IReadModelDefinitionsStorage"/> for the event store.
    /// </summary>
    IReadModelDefinitionsStorage ReadModels { get; }

    /// <summary>
    /// Gets the <see cref="IEventSeedingStorage"/> for global event seeding at the event store level.
    /// </summary>
    IEventSeedingStorage EventSeeding { get; }

    /// <summary>
    /// Checks whether first-time kernel setup completed. Missing markers in older stores mean uninitialized.
    /// </summary>
    /// <returns>Whether initialization completed.</returns>
    /// <exception cref="EventStoreInitializationNotSupported">The provider does not support initialization markers.</exception>
    Task<bool> IsInitialized() => throw new EventStoreInitializationNotSupported();

    /// <summary>
    /// Durably records successful first-time kernel setup. Only the store's initializer grain writes this marker.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="EventStoreInitializationNotSupported">The provider does not support initialization markers.</exception>
    Task MarkInitialized() => throw new EventStoreInitializationNotSupported();

    /// <summary>
    /// Checks the observer-enablement marker, independently of first-time kernel setup.
    /// Missing markers in legacy stores mean observer initialization has not completed.
    /// </summary>
    /// <returns>Whether observer initialization completed for the event store.</returns>
    /// <exception cref="EventStoreInitializationNotSupported">The provider does not support initialization markers.</exception>
    Task<bool> AreObserversInitialized() => throw new EventStoreInitializationNotSupported();

    /// <summary>
    /// Persists observer enablement after the initialization operation's cluster checks.
    /// This storage operation performs no initialization or runtime state changes itself.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="EventStoreInitializationNotSupported">The provider does not support initialization markers.</exception>
    Task MarkObserversInitialized() => throw new EventStoreInitializationNotSupported();

    /// <summary>
    /// Checks whether the store's one-time legacy sink inventory has completed.
    /// </summary>
    /// <returns>Whether every discovered database completed inventory.</returns>
    /// <exception cref="EventStoreInitializationNotSupported">The provider does not support initialization markers.</exception>
    Task<bool> IsSinkProvenanceInventoryComplete() => throw new EventStoreInitializationNotSupported();

    /// <summary>
    /// Durably records the store's legacy inventory after all discovered databases complete.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="EventStoreInitializationNotSupported">The provider does not support initialization markers.</exception>
    Task MarkSinkProvenanceInventoryComplete() => throw new EventStoreInitializationNotSupported();

    /// <summary>
    /// Get a specific <see cref="IEventStoreNamespaceStorage"/> for a <see cref="EventStoreNamespaceName"/>.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to get for.</param>
    /// <returns>The <see cref="IEventStoreNamespaceStorage"/> instance.</returns>
    /// <remarks>
    /// Every caller asking for the same <see cref="EventStoreNamespaceName"/> gets the same instance, including
    /// callers racing on a cold cache. The namespace storage owns the namespace's sinks, and those keep in-memory
    /// state — bulk-mode flags, in-replay flags, per-key state caches — that a second instance would not see. Two
    /// instances for one namespace split that state, which is the failure <see cref="IStorage.Clear"/> describes.
    /// Namespace names are matched exactly; they are derived byte for byte into physical database names.
    /// </remarks>
    IEventStoreNamespaceStorage GetNamespace(EventStoreNamespaceName @namespace);

    /// <summary>
    /// Drop the data stored for a namespace. Called once the namespace's observers have been removed.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> whose data to drop.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Storage providers that keep a namespace's data apart from the other namespaces override this. The default
    /// does nothing, leaving the data in place.
    /// </remarks>
    Task DropNamespace(EventStoreNamespaceName @namespace) => Task.CompletedTask;

    /// <summary>Drops namespace data for the exact lifecycle checkpoint that issued the operation.</summary>
    /// <param name="removal">The persisted removal checkpoint.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Providers that guard the physical drop with the lifecycle can override this entry point.</remarks>
    Task DropNamespaceForIncarnation(NamespaceLifecycle removal) => DropNamespace(removal.Namespace);

    /// <summary>
    /// Forgets node-local cached state for a namespace without deleting its data.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> whose cached state to forget.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Providers can release cached storage, handles, and connections. The default does nothing.
    /// </remarks>
    Task ForgetNamespace(EventStoreNamespaceName @namespace) => Task.CompletedTask;

    /// <summary>
    /// Checks whether the exact namespace casing has its own persisted data, without resolving aliases or creating data.
    /// </summary>
    /// <param name="namespace">The exact namespace name.</param>
    /// <returns>True only when data is stored under exactly this name, not under a case variant.</returns>
    Task<bool> HasOwnNamespaceData(EventStoreNamespaceName @namespace) => Task.FromResult(false);

    /// <summary>
    /// Resolve the existing physical namespace database name for a discard preview, without provisioning storage.
    /// </summary>
    /// <param name="namespace">The namespace whose database is addressed.</param>
    /// <param name="requireRemovable">Whether to refuse a namespace whose database cannot be safely removed.</param>
    /// <returns>The database name, or null when there is no database bound to the namespace.</returns>
    /// <exception cref="NotSupportedException">The provider cannot do this.</exception>
    Task<string?> GetNamespaceDatabaseName(EventStoreNamespaceName @namespace, bool requireRemovable = false) => throw new NotSupportedException();

    /// <summary>
    /// Checks whether data of a dropped namespace is still stored, for instance because a late write recreated it.
    /// </summary>
    /// <param name="namespace">The exact namespace name.</param>
    /// <returns>True when the namespace's data exists.</returns>
    /// <remarks>
    /// Storage providers that override <see cref="DropNamespace"/> override this as well. The default says nothing
    /// remains, matching a <see cref="DropNamespace"/> that leaves the data in place. Operator reconciliation uses
    /// this read to verify an outstanding drop without reissuing it.
    /// </remarks>
    Task<bool> NamespaceDataRemains(EventStoreNamespaceName @namespace) => Task.FromResult(false);

    /// <summary>Finds a free physical data location for a recreated namespace on its routed storage.</summary>
    /// <param name="name">The logical namespace.</param>
    /// <param name="afterGeneration">The high-water mark; only higher generations may be proposed.</param>
    /// <returns>A verified free reservation, or null when this namespace cannot be separated.</returns>
    Task<NamespaceDataReservation?> ReserveRecreatedNamespaceData(EventStoreNamespaceName name, long afterGeneration) =>
        Task.FromResult<NamespaceDataReservation?>(null);

    /// <summary>Checks whether data belonging to the given removal checkpoint still exists.</summary>
    /// <param name="removal">The removal checkpoint identifying the data location being dropped.</param>
    /// <returns>True when the data from that lifetime exists.</returns>
    Task<bool> NamespaceDataRemains(NamespaceLifecycle removal) => NamespaceDataRemains(removal.Namespace);
}
