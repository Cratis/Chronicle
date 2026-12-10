// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Deactivates grains that belong to an event store namespace.
/// </summary>
public interface INamespaceGrainDeactivation
{
    /// <summary>
    /// Requests deactivation of matching grains across the cluster.
    /// </summary>
    /// <param name="eventStore">The event store the namespace belongs to.</param>
    /// <param name="namespace">The namespace whose grains to deactivate.</param>
    /// <param name="waitUntilDeactivated">Whether to wait for the matching activations to disappear, up to a timeout.</param>
    /// <returns>A task representing the deactivation sweep.</returns>
    Task DeactivateGrainsOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, bool waitUntilDeactivated);

    /// <summary>
    /// Takes the inventory of matching grains and sends each a deactivation request, without waiting for the requests to be acknowledged.
    /// </summary>
    /// <param name="eventStore">The event store the namespace belongs to.</param>
    /// <param name="namespace">The namespace whose grains to deactivate.</param>
    /// <param name="budget">The longest the inventory may take.</param>
    /// <returns>
    /// A task that completes once the inventory is taken and the requests are sent. Its result completes when every request
    /// has been acknowledged; a request that fails is logged rather than faulting it.
    /// </returns>
    /// <exception cref="NamespaceGrainInventoryTimedOut">The inventory did not finish within <paramref name="budget"/>; no request was sent.</exception>
    /// <remarks>
    /// The inventory is taken before this returns, so a grain activated after a later step (such as a recreated namespace)
    /// is never selected. A caller running inside a grain call uses this when awaiting the acknowledgements could deadlock.
    /// An inventory that fails or times out sends no request, so a late inventory result can never dispatch requests.
    /// </remarks>
    Task<Task> RequestDeactivationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget);

    /// <summary>
    /// Takes the inventory of matching grains and, when any remain, sends each a deactivation request without waiting for it.
    /// </summary>
    /// <param name="eventStore">The event store the namespace belongs to.</param>
    /// <param name="namespace">The namespace whose grains to deactivate.</param>
    /// <param name="budget">The longest the inventory may take.</param>
    /// <returns>True when no matching grain is active anywhere in the cluster; false when deactivation was requested.</returns>
    /// <exception cref="NamespaceGrainInventoryTimedOut">The inventory did not finish within <paramref name="budget"/>; no request was sent.</exception>
    /// <remarks>
    /// A grain that is still deactivating, for instance flushing its state from its deactivation callback, is still in the
    /// inventory. The caller never blocks on deactivation: it asks again later until the inventory is empty. The namespace
    /// lifecycle owner is never part of the inventory.
    /// </remarks>
    Task<bool> TryDrain(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan budget);
}
