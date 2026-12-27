// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// There is no other activation to agree with while the projection is unsubscribed, so the step keeps its address.
/// </summary>
public class and_a_collapsing_projection_is_unsubscribed : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    protected override void OnDelivered() => _observer.GetSubscription().Returns(ObserverSubscription.Unsubscribed);

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_the_next_call_to_the_same_address() => string.Join(", ", _addresses).ShouldEqual($"{FirstAddress}, {FirstAddress}");
}
