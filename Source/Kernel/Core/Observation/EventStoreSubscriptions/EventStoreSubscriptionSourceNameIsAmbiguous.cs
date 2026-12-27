// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// The exception that is thrown when a subscription is registered for a source that is not registered under that name, but under more than one other casing of it.
/// </summary>
/// <param name="subscription">The subscription.</param>
/// <param name="written">The source the subscription names.</param>
/// <remarks>The message does not list the registered names, since the caller may not be allowed to read those event stores.</remarks>
public class EventStoreSubscriptionSourceNameIsAmbiguous(EventStoreSubscriptionId subscription, EventStoreName written)
    : Exception($"Subscription '{subscription}' names source event store '{written}'. No event store is registered under exactly that name, but more than one is registered under the same name in another casing. Use the name of the source event store exactly as it appears in the list of event stores.");
