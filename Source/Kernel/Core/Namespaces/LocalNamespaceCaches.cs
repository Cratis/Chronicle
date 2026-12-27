// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Releases the silo's encryption key, admission, storage, and casing caches for a namespace.</summary>
/// <param name="storage">The infrastructure storage.</param>
/// <param name="incarnations">The namespace admission check.</param>
/// <param name="namespaceCasing">The namespace casing cache.</param>
/// <param name="localSilo">The local silo's details.</param>
/// <param name="stateAdmission">The silo's grain state admission cache.</param>
/// <param name="keyStorage">The registered encryption key storage.</param>
/// <param name="logger">The cache release diagnostic logger.</param>
public sealed class LocalNamespaceCaches(
    IStorage storage,
    INamespaceIncarnations incarnations,
    INamespaceCasing namespaceCasing,
    ILocalSiloDetails localSilo,
    INamespaceStateAdmission stateAdmission,
    IEncryptionKeyStorage keyStorage,
    ILogger<LocalNamespaceCaches> logger) : ILocalNamespaceCaches
{
    /// <inheritdoc/>
    /// <remarks>
    /// Admission and cache release are not atomic. With namespace lifecycles, the window runs from the
    /// <see cref="INamespaceIncarnations.IsAdmitted"/> read until the eviction completes: a namespace recreated and
    /// used on this silo in that window can have its cached handles released. Without lifecycles there is no admission to check, so a
    /// late request always releases the handles. Only other providers are affected by this fallback; both built-in
    /// providers support lifecycles. Handles are recreated on next use, but an operation already holding them may
    /// fail once. Closing the window requires a storage contract change: eviction under the admission check or
    /// handles keyed by incarnation.
    /// </remarks>
    public async Task<bool> Forget(SiloAddress addressed, EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        stateAdmission.Evict(eventStore, @namespace);
        if (keyStorage is IEvictNamespaceEncryptionKeys evictable)
        {
            evictable.EvictNamespaceFromCache(eventStore, @namespace);
        }
        else if (keyStorage is IEvictEncryptionKeyCache)
        {
            logger.NamespaceKeyCacheEvictionUnsupported(keyStorage.GetType(), eventStore, @namespace);
        }

        if (!incarnations.SupportsLifecycle(eventStore) || !await incarnations.IsAdmitted(eventStore, @namespace))
        {
            await storage.GetEventStore(eventStore).ForgetNamespace(@namespace);
            namespaceCasing.Forget(eventStore, @namespace);
        }
        return addressed.Equals(localSilo.SiloAddress);
    }
}
