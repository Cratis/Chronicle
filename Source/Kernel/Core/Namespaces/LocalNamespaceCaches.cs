// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Namespaces;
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
    /// A removed namespace releases keys and grain state admission only: the first append may already hold storage
    /// for the replacement. Storage and casing are released during removal, while the lifecycle is still closing.
    /// The lifecycle read and cache release are not atomic: if a namespace is recreated and used on this silo in
    /// that window, a release that read the closing lifecycle can still invalidate cached handles. Without lifecycles,
    /// a late request always releases the handles. Handles are recreated on next use, but an operation already
    /// holding them may fail once.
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

        var forgetStorage = true;
        if (incarnations.SupportsLifecycle(eventStore))
        {
            var lifecycle = await incarnations.GetStorage(eventStore).NamespaceLifecycles.Get(@namespace);
            forgetStorage = lifecycle?.Status != NamespaceLifecycleStatus.Removed && !NamespaceAdmission.Admits(lifecycle);
        }

        if (forgetStorage)
        {
            await storage.GetEventStore(eventStore).ForgetNamespace(@namespace);
            namespaceCasing.Forget(eventStore, @namespace);
        }
        return addressed.Equals(localSilo.SiloAddress);
    }
}
