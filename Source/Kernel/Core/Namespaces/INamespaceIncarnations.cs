// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Routes namespace operations to their durable owner. The lifecycle - admission, removal and its refusal - is on
/// whenever the event store's storage supports it; issuing and checking incarnation tokens is opt-in.
/// </summary>
public interface INamespaceIncarnations
{
    /// <summary>Gets whether the deployment issues and checks incarnation tokens.</summary>
    bool Enabled { get; }

    /// <summary>Gets whether an event store's storage keeps namespace lifecycles, which puts its namespaces under the lifecycle.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <returns>True when namespace admission and removal go through the lifecycle owner.</returns>
    bool SupportsLifecycle(EventStoreName eventStore);

    /// <summary>
    /// Gets whether a namespace is admitted: it has no lifecycle (a legacy namespace), or its lifecycle is preparing or open.
    /// A namespace being removed, removed or awaiting recovery is not.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <returns>True when work for the namespace may go ahead.</returns>
    Task<bool> IsAdmitted(EventStoreName eventStore, EventStoreNamespaceName @namespace);

    /// <summary>Gets the provider's lifecycle capability, or refuses when the provider has none.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <returns>The provider capability.</returns>
    IHaveNamespaceIncarnations GetStorage(EventStoreName eventStore);

    /// <summary>Ensures a namespace through its owner, including already-listed names.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The requested namespace.</param>
    /// <returns>The acknowledged canonical namespace name.</returns>
    Task<EventStoreNamespaceName> Ensure(EventStoreName eventStore, EventStoreNamespaceName @namespace);

    /// <summary>Removes a namespace through its owner.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The requested namespace.</param>
    /// <param name="expectedIncarnation">The optional incarnation the caller means to remove, checked in the owner's turn.</param>
    /// <returns>Acknowledged deletion, never merely pending work.</returns>
    Task Remove(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId? expectedIncarnation = default);

    /// <summary>Resumes the exact observed removal without refreshing its identity or revision.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="operation">The observed operation.</param>
    /// <param name="revision">The observed revision.</param>
    /// <returns>The owner's acknowledgement.</returns>
    Task Resume(EventStoreName eventStore, EventStoreNamespaceName @namespace, Guid operation, long revision);

    /// <summary>Records storage evidence for the exact observed outstanding Drop or DeleteListing.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="operation">The observed operation.</param>
    /// <param name="revision">The observed revision.</param>
    /// <returns>The reconciliation acknowledgement without continuing removal.</returns>
    Task Reconcile(EventStoreName eventStore, EventStoreNamespaceName @namespace, Guid operation, long revision);

    /// <summary>Aborts the exact observed removal only when it is safe to replace its lifetime.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="operation">The observed operation.</param>
    /// <param name="revision">The observed revision.</param>
    /// <returns>The new lifetime's open acknowledgement.</returns>
    Task Abort(EventStoreName eventStore, EventStoreNamespaceName @namespace, Guid operation, long revision);

    /// <summary>Resolves stored casing without creating or admitting a namespace.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The requested namespace.</param>
    /// <returns>The stored name, if listed.</returns>
    Task<EventStoreNamespaceName?> GetCanonical(EventStoreName eventStore, EventStoreNamespaceName @namespace);

    /// <summary>Reads listed namespaces, excluding pending and terminal removal states.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <returns>The names eligible for forwarding subscriptions.</returns>
    Task<IEnumerable<EventStoreNamespaceName>> GetAll(EventStoreName eventStore);

    /// <summary>Checks a narrowly interleaved listing callback against persisted removal intent.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="incarnation">The exact closing identity.</param>
    /// <param name="operation">The exact removal operation.</param>
    /// <returns>The validation acknowledgement.</returns>
    Task ValidateForget(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId incarnation, Guid operation);
}
