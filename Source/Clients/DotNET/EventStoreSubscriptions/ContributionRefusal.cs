// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Represents why the kernel refused a contribution to an implicit event store subscription. The values mirror the kernel's.
/// </summary>
public enum ContributionRefusal
{
    /// <summary>
    /// Not refused.
    /// </summary>
    None = 0,

    /// <summary>
    /// A silo of the cluster does not yet fold contributions.
    /// </summary>
    NotYetAvailable = 1,

    /// <summary>
    /// An event store is reserved for the kernel.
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
    /// The live subscription is constrained in a way the contribution does not match.
    /// </summary>
    Constrained = 5,

    /// <summary>
    /// A pinned event type is already pinned at another generation.
    /// </summary>
    ConflictingPin = 6,

    /// <summary>
    /// The subscription changed repeatedly while the change was decided.
    /// </summary>
    Contended = 7,

    /// <summary>
    /// The contribution lists no event types.
    /// </summary>
    NoEventTypes = 8
}
