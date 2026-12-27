// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Extension methods for <see cref="IGrainFactory"/> for working with <see cref="IObserverStreams"/>.
/// </summary>
public static class ObserverStreamsGrainFactoryExtensions
{
    /// <summary>
    /// Gets the <see cref="IObserverStreams"/> grain answering for the streams of a specific silo.
    /// </summary>
    /// <param name="grainFactory"><see cref="IGrainFactory"/> to get the grain from.</param>
    /// <param name="siloAddress">The <see cref="SiloAddress"/> of the silo holding the streams.</param>
    /// <returns>The <see cref="IObserverStreams"/> grain for the silo.</returns>
    public static IObserverStreams GetObserverStreams(this IGrainFactory grainFactory, SiloAddress siloAddress) =>
        grainFactory.GetGrain<IObserverStreams>(siloAddress.ToParsableString());
}
