// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// Live delivery follows the address of the current subscription, so a step that kept the old one would run a second
/// activation of the projection beside it.
/// </summary>
public class and_a_collapsing_projection_gets_another_address : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    protected override void OnDelivered() => _observer.GetSubscription().Returns(SubscriptionAt(SecondAddress));

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_the_next_call_to_the_new_address() => string.Join(", ", _addresses).ShouldEqual($"{FirstAddress}, {SecondAddress}");
}
