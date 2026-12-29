// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// The exception that is thrown when a change to an event store subscription could not be appended.
/// </summary>
/// <param name="subscriptionId">The subscription that was to be changed.</param>
/// <param name="codes">The codes that name why the append was refused.</param>
public class EventStoreSubscriptionAppendRefused(EventStoreSubscriptionId subscriptionId, string codes)
    : Exception($"The change to event store subscription '{subscriptionId}' could not be appended ({codes}). The server log has the details.");
