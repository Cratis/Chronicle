// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Controls access to the persisted state of namespace-scoped grains.</summary>
public interface INamespaceStateAdmission
{
    /// <summary>Requires an admitted namespace and returns its incarnation, if known.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <returns>The admitted incarnation or null when there is no lifecycle.</returns>
    /// <exception cref="NamespaceClosing">The namespace is no longer admitted during removal.</exception>
    /// <exception cref="NamespaceRecoveryRequired">The namespace is no longer admitted and requires recovery.</exception>
    ValueTask<NamespaceIncarnationId?> Require(EventStoreName eventStore, EventStoreNamespaceName @namespace);

    /// <summary>Forgets the admission decision for the namespace on this silo.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    void Evict(EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
