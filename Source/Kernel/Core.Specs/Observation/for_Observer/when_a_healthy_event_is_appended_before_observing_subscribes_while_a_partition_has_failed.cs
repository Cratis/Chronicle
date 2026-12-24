// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_healthy_event_is_appended_before_observing_subscribes_while_a_partition_has_failed : given.a_healthy_event_appended_before_observing_subscribes
{
    EventSequenceNumber _cursorUndelivered;
    EventSequenceNumber _cursorDelivered;

    async Task Because()
    {
        await ConcludeFirstCatchUp();
        _cursorUndelivered = _stateStorage.State.NextEventSequenceNumber;
        await RunStartedCatchUps();
        _cursorDelivered = _stateStorage.State.NextEventSequenceNumber;
    }

    [Fact] void should_start_from_the_beginning() => _cursorBefore.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_have_appended_the_event() => _log.Count.ShouldEqual(4);
    [Fact] void should_not_pass_the_event_before_it_is_handled() => _cursorUndelivered.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_start_one_new_catch_up() => (_started.Count - 1).ShouldEqual(1);
    [Fact] void should_deliver_the_event_once() => _readByCatchUps.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_event_once_handled() => _cursorDelivered.ShouldEqual((EventSequenceNumber)4UL);
}
