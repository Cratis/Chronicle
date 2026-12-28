// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// The exception that is thrown when a subscription names its source in another casing than the observed event store, and the name is registered in more than one casing.
/// </summary>
/// <param name="subscription">The subscription.</param>
/// <param name="written">The source the subscription names.</param>
/// <param name="observed">The event store the events come from.</param>
/// <param name="registered">The casings the name is registered in.</param>
public class EventStoreSubscriptionSourceIsAmbiguous(EventStoreSubscriptionId subscription, EventStoreName written, EventStoreName observed, IEnumerable<EventStoreName> registered)
    : Exception($"Subscription '{subscription}' names source event store '{written}', but the events come from '{observed}' and the name is registered in more than one casing: {string.Join(", ", registered.Select(name => $"'{name}'"))}. Events are not forwarded, since they could come from the wrong event store. Name the source in the subscription exactly as the event store the events come from: '{observed}'. If another subscription with the right name already replaces this one, remove this one.");
