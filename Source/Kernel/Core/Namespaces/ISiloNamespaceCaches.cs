// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Releases the local caches of removed namespaces on the silo named by the grain key.</summary>
public interface ISiloNamespaceCaches : IGrainWithStringKey
{
    /// <summary>Forgets the named namespace unless it has been admitted again.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The canonical namespace name.</param>
    /// <returns>Whether the addressed silo handled the request.</returns>
    Task<bool> Forget(EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
