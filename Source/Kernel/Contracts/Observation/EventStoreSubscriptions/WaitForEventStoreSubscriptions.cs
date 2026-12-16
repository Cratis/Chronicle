// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the request for waiting until event store subscriptions listen to their event types.
/// </summary>
[ProtoContract]
public class WaitForEventStoreSubscriptions
{
    /// <summary>
    /// Gets or sets the target event store name.
    /// </summary>
    [ProtoMember(1)]
    public string TargetEventStore { get; set; }

    /// <summary>
    /// Gets or sets the identifiers of the subscriptions to wait for.
    /// </summary>
    [ProtoMember(2, IsRequired = true)]
    public IList<string> SubscriptionIds { get; set; } = [];

    /// <summary>
    /// Gets or sets how long to wait for all the subscriptions together, in milliseconds. The kernel caps it at its configured subscription ready timeout.
    /// </summary>
    [ProtoMember(3)]
    public int TimeoutMilliseconds { get; set; }
}
