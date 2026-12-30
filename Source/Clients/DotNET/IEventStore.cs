// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Discovery;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Seeding;
using Cratis.Chronicle.Transactions;
using Cratis.Chronicle.Webhooks;

namespace Cratis.Chronicle;

/// <summary>
/// Defines the event store API surface.
/// </summary>
public interface IEventStore
{
    /// <summary>
    /// Gets the <see cref="Name"/> for the event store.
    /// </summary>
    EventStoreName Name { get; }

    /// <summary>
    /// Gets the namespace for the event store.
    /// </summary>
    EventStoreNamespaceName Namespace { get; }

    /// <summary>
    /// Gets the <see cref="IChronicleConnection"/> used for the <see cref="IEventStore"/>.
    /// </summary>
    IChronicleConnection Connection { get; }

    /// <summary>
    /// Gets the <see cref="IClientArtifactsProvider"/> for the event store.
    /// </summary>
    IUnitOfWorkManager UnitOfWorkManager { get; }

    /// <summary>
    /// Gets the <see cref="IEventTypes"/> for the event store.
    /// </summary>
    IEventTypes EventTypes { get; }

    /// <summary>
    /// Gets the <see cref="IEventSources"/> for the event store.
    /// </summary>
    /// <exception cref="EventSourcesNotSupported">Thrown when the implementation does not support event sources.</exception>
    IEventSources EventSources => throw new EventSourcesNotSupported(GetType());

    /// <summary>
    /// Gets the <see cref="IConstraints"/> for the event store.
    /// </summary>
    IConstraints Constraints { get; }

    /// <summary>
    /// Gets the <see cref="IEventLog"/> event sequence.
    /// </summary>
    IEventLog EventLog { get; }

    /// <summary>
    /// Gets the <see cref="IJobs"/> for the event store.
    /// </summary>
    IJobs Jobs { get; }

    /// <summary>
    /// Gets the <see cref="IReactors"/> for the event store.
    /// </summary>
    IReactors Reactors { get; }

    /// <summary>
    /// Gets occurrence effect receipts bound to this store and namespace.
    /// </summary>
    /// <exception cref="OccurrencesNotSupported">This implementation does not support occurrences.</exception>
    IOccurrences Occurrences => throw new OccurrencesNotSupported();

    /// <summary>
    /// Gets the <see cref="IReducers"/> for the event store.
    /// </summary>
    IReducers Reducers { get; }

    /// <summary>
    /// Gets the <see cref="IProjections"/> for the event store.
    /// </summary>
    IProjections Projections { get; }

    /// <summary>
    /// Gets the <see cref="IWebhooks"/> for the event store.
    /// </summary>
    IWebhooks Webhooks { get; }

    /// <summary>
    /// Gets the <see cref="ISecrets"/> for the event store: the write-only store of secrets the kernel uses when it calls external services.
    /// </summary>
    /// <exception cref="NotSupportedException">The event store does not support secrets.</exception>
    ISecrets Secrets => throw new NotSupportedException("Secrets are not supported by this event store.");

    /// <summary>
    /// Gets the <see cref="IExternalServices"/> for the event store.
    /// </summary>
    IExternalServices ExternalServices { get; }

    /// <summary>
    /// Gets the <see cref="IEventStoreSubscriptions"/> for the event store.
    /// </summary>
    IEventStoreSubscriptions Subscriptions { get; }

    /// <summary>
    /// Gets the <see cref="IObservers"/> for the event store, for operating on its observers.
    /// </summary>
    /// <remarks>
    /// Optional, so that an existing implementation of this interface - a test double, a scenario harness in a
    /// consuming framework - keeps compiling and loading without change. Adding a required member to an interface
    /// this widely implemented breaks every implementer at type-load time, before any of their code runs. The real
    /// event store implements it; anything that does not says so by throwing rather than by quietly answering.
    /// </remarks>
    /// <exception cref="ObserversNotSupported">Thrown when the implementation does not support operating on observers.</exception>
    IObservers Observers => throw new ObserversNotSupported(GetType());

    /// <summary>
    /// Gets the <see cref="IFailedPartitions"/> for the event store.
    /// </summary>
    IFailedPartitions FailedPartitions { get; }

    /// <summary>
    /// Gets the <see cref="IReadModels"/> for the event store.
    /// </summary>
    IReadModels ReadModels { get; }

    /// <summary>
    /// Gets the <see cref="IReadModelReactors"/> for the event store.
    /// </summary>
    IReadModelReactors ReadModelReactors { get; }

    /// <summary>
    /// Gets the <see cref="IEventSeeding"/> for the event store.
    /// </summary>
    IEventSeeding Seeding { get; }

    /// <summary>
    /// Gets the <see cref="IPatterns"/> for the event store.
    /// </summary>
    /// <remarks>
    /// Optional, so that an existing implementation of this interface - a test double, a scenario harness in a
    /// consuming framework - keeps compiling and loading without change. Adding a required member to an interface
    /// this widely implemented breaks every implementer at type-load time, before any of their code runs. The real
    /// event store implements it; anything that does not says so by throwing rather than by quietly answering.
    /// </remarks>
    /// <exception cref="PatternsNotSupported">Thrown when the implementation does not support behavior patterns.</exception>
    IPatterns Patterns => throw new PatternsNotSupported(GetType());

    /// <summary>
    /// Gets the <see cref="Branches.IBranches"/>: the rehearsals and branches of the namespace.
    /// </summary>
    /// <remarks>
    /// Optional for the same reason as <see cref="Patterns"/>: the real event store implements it, and anything that does
    /// not says so by throwing.
    /// </remarks>
    /// <exception cref="Branches.BranchesNotSupported">Thrown when the implementation does not support rehearsals and branches.</exception>
    Branches.IBranches Branches => throw new Branches.BranchesNotSupported(GetType());

    /// <summary>
    /// Gets the <see cref="IPIIManager"/> for managing PII encryption keys (GDPR right-to-erasure) for the event store.
    /// </summary>
    IPIIManager PII { get; }

    /// <summary>
    /// Gets the <see cref="IIdentityManager"/> for managing identities for the event store.
    /// </summary>
    IIdentityManager Identities { get; }

    /// <summary>
    /// Gets what became of the declared artifacts the last time <see cref="RegisterAll"/> ran.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is <see cref="RegistrationOutcome.NotRun"/> until <see cref="RegisterAll"/> has completed, and from then on
    /// reports every declared projection artifact as either registered or failed, carrying the failure that stopped it.
    /// It is read-only and decides nothing - what a consumer does about a failed artifact is the consumer's call.
    /// </para>
    /// <para>
    /// Registration is wired to the connection lifecycle, so it runs on its own; reading this property never triggers
    /// it. To block until it has run, use <c language="csharp">RegistrationWaitExtensions.WaitForRegistration</c>. Do not poll
    /// <see cref="Connections.IConnectionLifecycle.IsConnected"/> as a substitute - see
    /// <see cref="RegistrationOutcome"/> for why that races.
    /// </para>
    /// </remarks>
    RegistrationOutcome Registration { get; }

    /// <summary>
    /// Gets the artifacts found by the last completed discovery pass, or <see cref="DiscoveryReport.NotRun"/>.
    /// Reading this does not trigger discovery or indicate registration success.
    /// </summary>
    DiscoveryReport Discovery => DiscoveryReport.NotRun;

    /// <summary>
    /// Discover all artifacts for the event store.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task DiscoverAll();

    /// <summary>
    /// Register all artifacts for the event store.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task RegisterAll();

    /// <summary>
    /// Registers definitions as a deployment step without starting observers or seeding events.
    /// </summary>
    /// <param name="generation">A monotonic deployment generation; zero sends no generation.</param>
    /// <param name="cancellationToken">Cancellation for waiting for services and between registration steps.</param>
    /// <returns>The fingerprint and generation of the registered definitions.</returns>
    /// <exception cref="DefinitionsRegistrationNotSupported">The implementation does not support definitions registration.</exception>
    Task<DefinitionsRegistration> RegisterDefinitions(DeploymentGeneration? generation = default, CancellationToken cancellationToken = default) =>
        throw new DefinitionsRegistrationNotSupported(GetType());

    /// <summary>
    /// Get an event sequence by id.
    /// </summary>
    /// <param name="id">The identifier of the event sequence to get.</param>
    /// <returns><see cref="IEventSequence"/> instance.</returns>
    IEventSequence GetEventSequence(EventSequenceId id);

    /// <summary>
    /// List namespaces in the event store.
    /// </summary>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>An asynchronous enumerable for all namespace names.</returns>
    Task<IEnumerable<EventStoreNamespaceName>> GetNamespaces(CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove a namespace from the event store, together with its observers, their reminders and the data Chronicle
    /// stores for it. Clients connected to the namespace must stop using it first. Removing a namespace that does not
    /// exist does nothing; the default namespace cannot be removed.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to remove.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">The event store does not support removing namespaces.</exception>
    Task RemoveNamespace(EventStoreNamespaceName @namespace, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Removing a namespace is not supported by this event store");

    /// <summary>
    /// Remove a namespace from the event store only when its current incarnation is the one the caller captured. A
    /// different current incarnation refuses the removal and changes nothing; removing an incarnation that is already
    /// removed succeeds. Otherwise as <see cref="RemoveNamespace(EventStoreNamespaceName, CancellationToken)"/>.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to remove.</param>
    /// <param name="incarnation">The <see cref="NamespaceIncarnationId"/> the caller means to remove.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">The event store does not support removing namespaces.</exception>
    /// <exception cref="ArgumentException">The incarnation is empty.</exception>
    /// <exception cref="Namespaces.NamespaceBindingsNotSupported">The kernel predates removal of a pinned incarnation. Nothing was removed.</exception>
    Task RemoveNamespaceIncarnation(EventStoreNamespaceName @namespace, NamespaceIncarnationId incarnation, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Removing a namespace is not supported by this event store");
}
