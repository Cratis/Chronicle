// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Releases the silo's storage and casing caches for a removed namespace.</summary>
/// <param name="storage">The infrastructure storage.</param>
/// <param name="incarnations">The namespace admission check.</param>
/// <param name="namespaceCasing">The namespace casing cache.</param>
/// <param name="localSilo">The local silo's details.</param>
public sealed class LocalNamespaceCaches(
    IStorage storage,
    INamespaceIncarnations incarnations,
    INamespaceCasing namespaceCasing,
    ILocalSiloDetails localSilo) : ILocalNamespaceCaches
{
    /// <inheritdoc/>
    public async Task<bool> Forget(SiloAddress addressed, EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // A call can outlive its caller's wait and arrive after the namespace was recreated.
        if (!incarnations.SupportsLifecycle(eventStore) || !await incarnations.IsAdmitted(eventStore, @namespace))
        {
            await storage.GetEventStore(eventStore).ForgetNamespace(@namespace);
            namespaceCasing.Forget(eventStore, @namespace);
        }
        return addressed.Equals(localSilo.SiloAddress);
    }
}
