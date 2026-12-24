// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

/// <summary>
/// A redacted event has a type that is never registered, so the catch-up of an observer of all events does not read it.
/// Starting another catch-up for it would read nothing again, without end.
/// </summary>
public class and_only_a_redacted_event_follows_for_an_observer_of_all_events : given.an_observer_of_all_events_with_one_partition_being_caught_up
{
    void Establish()
    {
        GivenNextEventOfAnyType(43UL);
        GivenNextEventOfARegisteredType(EventSequenceNumber.Unavailable);
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, _lastHandledEventSequenceNumber);

    [Fact] void should_not_start_another_catch_up() => CheckDidNotStartCatchupJob();
    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] void should_not_change_the_next_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_nextEventSequenceNumber);
    [Fact] void should_not_change_the_last_handled_event() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(_lastHandledEventSequenceNumber);
}
