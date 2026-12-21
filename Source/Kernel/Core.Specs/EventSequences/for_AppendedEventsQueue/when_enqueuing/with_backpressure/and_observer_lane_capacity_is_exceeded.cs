// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_backpressure;

public class and_observer_lane_capacity_is_exceeded : given.a_backpressure_queue_with_one_subscriber
{
    readonly TaskCompletionSource _deliveryStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _observer.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>()).Returns(_ =>
    {
        _deliveryStarted.TrySetResult();
        return WaitForTeardown();
    });

    async Task Because()
    {
        await Enqueue(0);

        // The first batch is out of ingress, but it still occupies the only slot in the observer's lane.
        await _deliveryStarted.Task.WaitAsync(_deadline, TimeProvider.System);
        await Enqueue(1);
        await _secondBatchRouted.Task.WaitAsync(_deadline, TimeProvider.System);
    }

    [Fact] void should_report_the_lagging_lane() => _spillReasons.ShouldContainOnly([AppendedEventsQueueSpillReasons.LaggingBacklog]);
    [Fact] Task should_request_catch_up() => _observer.Received(1).CatchUp();
    [Fact] async Task should_remove_the_live_subscription() => (await _queue.GetSubscriptions()).ShouldBeEmpty();
}
