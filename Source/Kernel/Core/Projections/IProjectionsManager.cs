// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines a system that is responsible for supervises projections in the system.
/// </summary>
[Version(3)]
public interface IProjectionsManager : IGrainWithStringKey
{
    /// <summary>
    /// Ensure the existence of the projections manager.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A no-op call whose only purpose is activating the grain, so it must not queue FIFO behind whatever
    /// else is already pending on this non-reentrant grain (typically a client Register() fan-out during a
    /// rolling redeploy) - the silo's own startup path calls this and has no resilience against waiting on
    /// a busy queue for work this call never does (#3848).
    /// </remarks>
    [AlwaysInterleave]
    Task Ensure();

    /// <summary>
    /// Ensure healthy active projections are subscribed in the given namespace, joining any pending pass for it.
    /// </summary>
    /// <param name="namespace">The namespace to reconcile.</param>
    /// <returns>A task that completes after healthy subscriptions; retired observers are skipped and artifact failures are logged for retry.</returns>
    [AlwaysInterleave]
    Task EnsureSubscribedIn(EventStoreNamespaceName @namespace);

    /// <summary>
    /// Reconcile subscriptions for disconnected projections, at most once per namespace during the last admitted request's cooldown.
    /// This does not force observers with established subscriptions to subscribe again.
    /// </summary>
    /// <param name="namespace">The namespace to reconcile.</param>
    /// <param name="cooldown">The minimum time before another repair request is admitted for this namespace. Non-positive values skip repair.</param>
    /// <returns>A task that completes after reconciliation or immediately if the request is not admitted.</returns>
    [AlwaysInterleave]
    Task RepairSubscribedIn(EventStoreNamespaceName @namespace, TimeSpan cooldown);

    /// <summary>
    /// Get all the <see cref="ProjectionDefinition">projection definitions</see> available.
    /// </summary>
    /// <returns>A collection of <see cref="ProjectionDefinition"/>.</returns>
    [AlwaysInterleave]
    Task<IEnumerable<ProjectionDefinition>> GetProjectionDefinitions();

    /// <summary>
    /// Get a persisted <see cref="ProjectionDefinition"/>, including one that is not (yet) part of the registered state.
    /// </summary>
    /// <param name="identifier">The <see cref="ProjectionId"/> of the projection.</param>
    /// <returns>The stored <see cref="ProjectionDefinition"/>, or null when none is stored.</returns>
    [AlwaysInterleave]
    Task<ProjectionDefinition?> GetStoredProjectionDefinition(ProjectionId identifier);

    /// <summary>
    /// Get registered, in-flight and persisted projections producing a read model, including its named projection.
    /// </summary>
    /// <param name="readModel">The target read model.</param>
    /// <param name="namedProjection">The named projection, if any.</param>
    /// <returns>The matching projection definitions.</returns>
    [AlwaysInterleave]
    Task<IEnumerable<ProjectionDefinition>> GetProducersFor(ReadModelIdentifier readModel, ProjectionId? namedProjection);

    /// <summary>
    /// Get all the projections with their declaration representation.
    /// </summary>
    /// <returns>A collection of <see cref="ProjectionWithDeclaration"/>.</returns>
    Task<IEnumerable<ProjectionWithDeclaration>> GetProjectionDeclarations();

    /// <summary>
    /// Register a set of <see cref="ProjectionDefinition"/> for the event store it belongs to.
    /// </summary>
    /// <param name="definitions">A collection of <see cref="ProjectionDefinition"/>.</param>
    /// <param name="fullSetOwner">
    /// When set, the registration is the complete set of projections for that <see cref="ProjectionOwner"/> and any
    /// registered projection with the same owner that is not in the set is retired: its observer is unsubscribed in
    /// every namespace, its jobs and failed partitions are cleared, its definition is removed from the engine and from
    /// storage, and its sink container is left untouched. Leave unset for a partial registration (for example saving a
    /// single projection), which must never retire anything.
    /// </param>
    /// <param name="registrant">
    /// Optional identity of the application registering. It is recorded per projection, and a full set only retires
    /// projections the same registrant registered - applications sharing an event store never retire each other's.
    /// </param>
    /// <param name="version">
    /// Optional software version of the registering application, as a semantic version. It is stored with each
    /// definition. A definition whose stored version is greater than this one is left out - a registration from an
    /// older client never overwrites a newer one - and a full set that is older than any stored projection of its owner
    /// retires nothing. A missing or unparseable version, on either side, leaves registration unguarded.
    /// </param>
    /// <returns>Awaitable task.</returns>
    Task Register(IEnumerable<ProjectionDefinition> definitions, ProjectionOwner? fullSetOwner = null, string? registrant = null, string? version = null);

    /// <summary>
    /// Register a set of <see cref="ProjectionDefinition"/>, sharing the work with every identical registration in flight.
    /// </summary>
    /// <param name="signature">
    /// The <see cref="ProjectionRegistrationSignature"/> of the registration, computed by the caller from the content
    /// it is sending so that the grain's turn is not spent on it.
    /// </param>
    /// <param name="definitions">The definitions to register.</param>
    /// <param name="fullSetOwner">The owner whose full set this is, if any; as for <see cref="Register"/>.</param>
    /// <param name="registrant">The application registering, if it identified itself; as for <see cref="Register"/>.</param>
    /// <param name="version">The registering application's version, if known; as for <see cref="Register"/>.</param>
    /// <param name="cancellation">
    /// Cancelled when the caller has stopped waiting. The registration is abandoned when every caller sharing it has: it
    /// leaves the queue, and is skipped if it is still waiting for the grain's turn.
    /// </param>
    /// <returns>Awaitable task, completing when the shared registration has.</returns>
    /// <exception cref="Registrations.RegistrationBusyException">The registration waited for a place for longer than the configured queue age; the caller should retry later.</exception>
    /// <remarks>
    /// After a kernel restart every replica of a client, and each of its retries, registers the same set. Queueing each
    /// behind the last made the queue outlast the callers' timeout, and the callers' retries then lengthened it. A
    /// registration whose signature matches one already in flight waits for that one instead, and gets its outcome.
    /// How many distinct registrations are applied at once is bounded, and the rest wait in arrival order.
    /// </remarks>
    [AlwaysInterleave]
    Task RegisterShared(string signature, IEnumerable<ProjectionDefinition> definitions, ProjectionOwner? fullSetOwner = null, string? registrant = null, string? version = null, GrainCancellationToken? cancellation = null);

    /// <summary>
    /// Removes an orphaned projection and its observer in every namespace, serialized with registration.
    /// Kernel-owned definitions and projections declared by a connected client are refused.
    /// </summary>
    /// <param name="identifier">The projection identifier.</param>
    /// <returns>The removal result. Projection refusals are store-wide and have no blocking namespace.</returns>
    Task<ObserverRemovalResult> Remove(ProjectionId identifier);

    /// <summary>
    /// Forget a single registered projection.
    /// </summary>
    /// <param name="identifier">The <see cref="ProjectionId"/> of the projection to forget.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Called when an observer is removed outright, so that the manager stops treating the projection as registered.
    /// Without this the definition survives in the manager's own state and the next activation subscribes it again,
    /// recreating the very observer records the removal just deleted. The projection is evicted from the engine and
    /// its own grain state is cleared; its sink container is left untouched, as it is everywhere else.
    /// Forgetting a projection this manager does not know is a no-op, so a removal that partially failed can be
    /// repeated safely.
    /// </remarks>
    Task Forget(ProjectionId identifier);
}
