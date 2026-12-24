// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// The exception that is thrown when a subscription names its source in another casing than the observed event store, and both names are registered.
/// </summary>
/// <param name="subscription">The subscription.</param>
/// <param name="written">The source the subscription names.</param>
/// <param name="observed">The event store the events come from.</param>
public class EventStoreSubscriptionSourceIsAmbiguous(EventStoreSubscriptionId subscription, EventStoreName written, EventStoreName observed)
    : Exception($"Subscription '{subscription}' names source event store '{written}', but the events come from '{observed}' and both are registered as event stores. Events are not forwarded, since they could come from the wrong one.");
