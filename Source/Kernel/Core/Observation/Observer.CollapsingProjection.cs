// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// The address the first subscription of a collapsing projection was given in this activation. It outlives the subscription,
    /// because a delivery can still be running when the projection is unsubscribed.
    /// </summary>
    SiloAddress? _collapsingProjectionAddress;

    /// <summary>
    /// Gets the address to subscribe a subscriber with.
    /// </summary>
    /// <typeparam name="TObserverSubscriber">The type of subscriber being subscribed.</typeparam>
    /// <param name="siloAddress">The <see cref="SiloAddress"/> the subscription was requested with.</param>
    /// <returns>The <see cref="SiloAddress"/> to hold in the subscription.</returns>
    /// <remarks>
    /// The address is part of the key of the subscriber, and every silo subscribes the projections it knows with its own address.
    /// A collapsing projection relies on a single activation to apply its events one call at a time, so a new address would start
    /// a second activation beside one that may still be handling events. The address does not decide where that activation runs.
    /// </remarks>
    SiloAddress GetSubscriptionAddress<TObserverSubscriber>(SiloAddress siloAddress)
        where TObserverSubscriber : IObserverSubscriber =>
        typeof(TObserverSubscriber).IsAssignableTo(typeof(ICollapsingProjectionObserverSubscriber))
            ? _collapsingProjectionAddress ??= siloAddress
            : siloAddress;
}
