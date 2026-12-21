// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// An opaque comparison token for a subscription's committed registration and its activation-local touches.
/// </summary>
[ProtoContract]
public class EventStoreSubscriptionRevision
{
    /// <summary>
    /// Gets or sets the sequence number of the registration.
    /// </summary>
    [ProtoMember(1)]
    public ulong SequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the sequence number that opened the registration's lifetime.
    /// </summary>
    [ProtoMember(2)]
    public ulong LifetimeStart { get; set; }

    /// <summary>
    /// Gets or sets the activation that observed the registration.
    /// </summary>
    [ProtoMember(3)]
    public string ManagerActivationId { get; set; }

    /// <summary>
    /// Gets or sets the activation-local count of covered registrations of this subscription.
    /// </summary>
    [ProtoMember(4)]
    public ulong TouchCounter { get; set; }
}
