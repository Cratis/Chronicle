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
}
