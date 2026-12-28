// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// The watermark of the read model guards a projection keyed by event source, so its step is not made to ask before every call.
/// </summary>
public class and_a_projection_keyed_by_event_source_is_handled : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    int _questions;

    protected override Type SubscriberType => typeof(IProjectionObserverSubscriber);

    void Establish() => _observer.ClearReceivedCalls();

    protected override void OnDelivered() => _questions = _observer.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IObserver.GetSubscription));

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_both_calls() => _addresses.Count.ShouldEqual(2);
    [Fact] void should_ask_for_the_subscription_once() => _questions.ShouldEqual(1);
}
