// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Compliance;

/// <summary>Defines namespace-wide eviction of local encryption key caches.</summary>
public interface IEvictNamespaceEncryptionKeys
{
    /// <summary>Evicts every cached entry for the namespace without changing the backing store.</summary>
    /// <param name="eventStore">The event store that owns the namespace.</param>
    /// <param name="eventStoreNamespace">The namespace whose cached keys and absences are evicted.</param>
    void EvictNamespaceFromCache(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace);
}
