// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

/// <summary>
/// The cursor is past the end of the replay, but only because of the events of other partitions.
/// </summary>
public class and_nothing_was_appended_after_the_replay : given.an_observer_with_an_unfinished_replay
{
    async Task Establish()
    {
        OnlyUnreadPartition(20UL);
        await EndReplayAndContinue();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 60UL };
        _eventSequence.Configure().GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(EventSequenceNumber.Unavailable);
    }

    Task Because() => LastContinuedReplayEnds(_replayEnd, handledAllEvents: true);

    [Fact] void should_not_hold_the_partition_for_a_replay() => _faultable.Persisted!.ReplayingPartitions.ShouldBeEmpty();
    [Fact] void should_not_hold_the_partition_for_a_catch_up() => _faultable.Persisted!.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] void should_not_leave_a_claim() => _faultable.Persisted!.PartitionClaims.ShouldBeEmpty();
}
