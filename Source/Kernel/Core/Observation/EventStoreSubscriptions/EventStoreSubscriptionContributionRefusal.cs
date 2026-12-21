// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents why a contribution to, or the withdrawal of a contribution from, an event store subscription was refused.
/// </summary>
public enum EventStoreSubscriptionContributionRefusal
{
    /// <summary>
    /// The change was not refused.
    /// </summary>
    None = 0,

    /// <summary>
    /// A silo of the cluster does not yet fold contributions, so none can be recorded.
    /// </summary>
    NotYetAvailable = 1,

    /// <summary>
    /// The source or the target event store is reserved for the kernel.
    /// </summary>
    KernelOwnedEventStore = 2,

    /// <summary>
    /// The owner is empty or too long.
    /// </summary>
    InvalidOwner = 3,

    /// <summary>
    /// The subscription identifier is already live for a different source event store.
    /// </summary>
    IdentifierInUse = 4,

    /// <summary>
    /// The live subscription is constrained in a way the contribution does not match. See the constraints.
    /// </summary>
    Constrained = 5,

    /// <summary>
    /// A pinned contribution names an event type at a generation other than the one already pinned.
    /// </summary>
    ConflictingPin = 6,

    /// <summary>
    /// The subscription changed repeatedly while the change was decided. Retry the operation.
    /// </summary>
    Contended = 7,

    /// <summary>
    /// The contribution lists no event types. An empty subscription would read every event type, so it is never accepted.
    /// </summary>
    NoEventTypes = 8
}
