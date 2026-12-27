// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_live_delivery_brings_the_retried_event_again : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish()
    {
        _events.Append(44, partition.Value.ToString()!);
        await Retry();
    }

    async Task Because()
    {
        await _observer.Handle(partition, [_events.At(44UL)]);
        await AppendAndDeliver(45, other_partition);
    }

    [Fact] void should_handle_the_retried_event_once() => _receivedByHealthyClient.Count(_ => _ == 44UL).ShouldEqual(1);
    [Fact] void should_handle_the_next_live_event() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(45));
    [Fact] void should_move_next_past_the_live_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(46));
}
