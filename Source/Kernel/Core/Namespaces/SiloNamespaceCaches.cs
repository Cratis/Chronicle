// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Servers;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Runs namespace cache release on the silo named by the grain key.</summary>
/// <param name="caches">The silo's namespace caches.</param>
[ServerInstancePlacement]
public sealed class SiloNamespaceCaches(ILocalNamespaceCaches caches) : Grain, ISiloNamespaceCaches
{
    /// <inheritdoc/>
    public async Task<bool> Forget(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        try
        {
            return await caches.Forget(SiloAddress.FromParsableString(this.GetPrimaryKeyString()), eventStore, @namespace);
        }
        finally
        {
            // Re-evaluate placement on the next call, including after a fallback during a rolling upgrade.
            DeactivateOnIdle();
        }
    }
}
