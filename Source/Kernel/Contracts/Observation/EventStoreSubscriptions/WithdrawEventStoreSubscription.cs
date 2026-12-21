// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Requests withdrawal of one subscription at a specified revision.
/// </summary>
[ProtoContract]
public class WithdrawEventStoreSubscription
{
    /// <summary>
    /// Gets or sets the target event store name.
    /// </summary>
    [ProtoMember(1)]
    public string TargetEventStore { get; set; }

    /// <summary>
    /// Gets or sets the subscription identifier.
    /// </summary>
    [ProtoMember(2)]
    public string Identifier { get; set; }

    /// <summary>
    /// Gets or sets the revision from the registering call.
    /// </summary>
    [ProtoMember(3)]
    public EventStoreSubscriptionRevision? Revision { get; set; }
}
