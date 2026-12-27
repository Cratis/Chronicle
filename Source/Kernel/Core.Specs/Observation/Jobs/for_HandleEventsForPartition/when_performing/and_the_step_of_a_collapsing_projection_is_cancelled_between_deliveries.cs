// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

/// <summary>
/// The observer can take a whole call timeout to answer, and a step that is told to stop must not wait for that.
/// </summary>
public class and_the_step_of_a_collapsing_projection_is_cancelled_between_deliveries : given.a_collapsing_projection_whose_subscription_changes_between_deliveries
{
    readonly CancellationTokenSource _cancellation = new();

    protected override void OnDelivered()
    {
        _observer.ClearReceivedCalls();
        _cancellation.Cancel();
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState, _cancellation.Token);

    void Destroy() => _cancellation.Dispose();

    [Fact] void should_only_deliver_the_first_call() => _addresses.Count.ShouldEqual(1);
    [Fact] void should_not_ask_the_observer_for_its_address_again() => _observer.DidNotReceive().GetSubscription();
}
