// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

/// <summary>
/// An event can be redacted after it was held back and before the catch-up reads it. Nothing is left to deliver then, so
/// starting a catch-up for the held-back event would read nothing again, without end.
/// </summary>
public class and_the_held_back_event_was_redacted_meanwhile : for_Observer.given.an_observer_with_skip_detection
{
    static readonly Key _partition = "Q";

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 9UL };
        await _observer.RegisterCatchingUpPartitions([_partition]);
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        EventSequenceDoesNotHaveNextEvent(9UL);
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, 9UL);

    [Fact] void should_not_start_another_catch_up() => CheckDidNotStartCatchupJob();
    [Fact] void should_not_keep_the_event_held_back() => (_stateStorage.State.HeldBackDeliveries ?? []).ShouldBeEmpty();
}
