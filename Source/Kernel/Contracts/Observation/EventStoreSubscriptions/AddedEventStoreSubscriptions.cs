// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Reports the results of registering a batch of event store subscriptions.
/// </summary>
[ProtoContract]
public class AddedEventStoreSubscriptions
{
    /// <summary>
    /// Gets or sets one result per requested subscription, in request order.
    /// </summary>
    [ProtoMember(1, IsRequired = true)]
    public IList<AddedEventStoreSubscription> Subscriptions { get; set; } = [];
}
