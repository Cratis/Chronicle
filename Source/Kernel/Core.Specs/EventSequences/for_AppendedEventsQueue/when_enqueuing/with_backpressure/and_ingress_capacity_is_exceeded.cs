// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_backpressure;

public class and_ingress_capacity_is_exceeded : given.a_backpressure_queue_with_one_subscriber
{
    protected override bool HoldIngressReader => true;

    async Task Because()
    {
        // The reader stays gated through the assertions, so no observer lane can take either batch.
        await Enqueue(0);
        await Enqueue(1);
    }

    [Fact] void should_report_the_full_ingress_queue() => _spillReasons.ShouldContainOnly([AppendedEventsQueueSpillReasons.QueueFull]);
    [Fact] Task should_request_catch_up() => _observer.Received(1).CatchUp();
    [Fact] async Task should_remove_the_live_subscription() => (await _queue.GetSubscriptions()).ShouldBeEmpty();
}
