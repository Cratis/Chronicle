// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// The exception that is thrown when an event store subscription could not be reconciled and no retry could be scheduled for it either.
/// </summary>
/// <param name="subscriptionId">The subscription that could not be reconciled.</param>
/// <param name="reconcileFailure">The failure that stopped the reconcile.</param>
/// <param name="scheduleFailure">The failure that stopped the retry from being scheduled.</param>
public class EventStoreSubscriptionRetryNotScheduled(EventStoreSubscriptionId subscriptionId, Exception reconcileFailure, Exception scheduleFailure)
    : Exception($"Event store subscription '{subscriptionId}' could not be reconciled, and no retry could be scheduled", new AggregateException(reconcileFailure, scheduleFailure));
