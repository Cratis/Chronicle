// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces;

/// <summary>Provides silo-addressed access to <see cref="ISiloNamespaceCaches"/> grains.</summary>
public static class SiloNamespaceCachesGrainFactoryExtensions
{
    /// <summary>Gets the namespace cache release target for a specific silo.</summary>
    /// <param name="grainFactory">The grain factory.</param>
    /// <param name="siloAddress">The silo to address.</param>
    /// <returns>The cache release target for the silo.</returns>
    public static ISiloNamespaceCaches GetSiloNamespaceCaches(this IGrainFactory grainFactory, SiloAddress siloAddress) =>
        grainFactory.GetGrain<ISiloNamespaceCaches>(siloAddress.ToParsableString());
}
