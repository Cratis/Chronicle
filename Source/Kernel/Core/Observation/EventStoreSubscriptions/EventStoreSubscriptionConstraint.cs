// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents what a live subscription is constrained by that a contribution does not match.
/// </summary>
public enum EventStoreSubscriptionConstraint
{
    /// <summary>
    /// The subscription's named-tag filter differs from the contribution's.
    /// </summary>
    NamedTags = 0,

    /// <summary>
    /// The subscription's generation delivery policy differs from the contribution's.
    /// </summary>
    GenerationDelivery = 1
}
