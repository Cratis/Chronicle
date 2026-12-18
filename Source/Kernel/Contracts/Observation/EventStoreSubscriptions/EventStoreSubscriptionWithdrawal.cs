// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Reports the outcome of a conditional withdrawal.
/// </summary>
[ProtoContract]
public class EventStoreSubscriptionWithdrawal
{
    /// <summary>
    /// Gets or sets the outcome of the withdrawal.
    /// </summary>
    [ProtoMember(1)]
    public EventStoreSubscriptionWithdrawalOutcome Outcome { get; set; }

    /// <summary>
    /// Gets or sets the latest committed revision, or null if the subscription is not live or the revision could not be read after the outcome was decided.
    /// </summary>
    [ProtoMember(2)]
    public EventStoreSubscriptionRevision? Current { get; set; }
}
