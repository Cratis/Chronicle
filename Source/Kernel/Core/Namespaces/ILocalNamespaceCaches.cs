// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Handles requests to release a silo's namespace caches.</summary>
public interface ILocalNamespaceCaches
{
    /// <summary>Forgets the local namespace caches unless the namespace has been admitted again.</summary>
    /// <param name="addressed">The silo the caller addressed.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The canonical namespace name.</param>
    /// <returns>Whether the request was handled on the addressed silo.</returns>
    Task<bool> Forget(SiloAddress addressed, EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
