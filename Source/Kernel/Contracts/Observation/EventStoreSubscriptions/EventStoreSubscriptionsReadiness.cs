// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents which event store subscriptions were not listening to their event types when the wait ended.
/// </summary>
[ProtoContract]
public class EventStoreSubscriptionsReadiness
{
    /// <summary>
    /// Gets or sets the identifiers of the subscriptions that were not ready in time. Empty when every subscription is ready.
    /// </summary>
    [ProtoMember(1, IsRequired = true)]
    public IList<string> NotReady { get; set; } = [];
}
