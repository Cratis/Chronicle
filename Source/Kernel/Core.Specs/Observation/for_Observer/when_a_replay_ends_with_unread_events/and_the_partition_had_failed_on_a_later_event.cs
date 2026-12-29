// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

/// <summary>
/// The partition failed on event 30 before the replay, and the replay stopped after event 20.
/// </summary>
public class and_the_partition_had_failed_on_a_later_event : given.an_observer_with_an_unfinished_replay
{
    static readonly EventSequenceNumber _failedBefore = 30UL;
    bool _isStillFailedDuringTheReplay;
    bool _isHeldAfterStoppingEarly;

    void Establish()
    {
        OnlyUnreadPartition(20UL);
        _failedPartitionsState.RegisterAttempt(_partlyRead, _failedBefore, ["boom"], string.Empty);
        var failedEvent = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _failedBefore);
        _eventSequenceStorage.Configure().GetEventAt(_failedBefore)
            .Returns(failedEvent with { Context = failedEvent.Context with { EventSourceId = _partlyRead.ToString() } });
    }

    async Task Because()
    {
        await EndReplayAndContinue();
        _isStillFailedDuringTheReplay = _failedPartitionsState.IsFailed(_partlyRead);
        await LastContinuedReplayEnds(25UL);
        _isHeldAfterStoppingEarly = _faultable.Persisted!.ReplayingPartitions.Contains(_partlyRead);
        await LastContinuedReplayEnds(_replayEnd, handledAllEvents: true, event_type);
    }

    [Fact] void should_replay_from_the_first_unread_event_each_time() => _continued.Select(_ => _.Request.FromSequenceNumber).ShouldEqual([(EventSequenceNumber)21UL, (EventSequenceNumber)26UL]);
    [Fact] void should_keep_the_failure_until_the_replay_has_passed_it() => _isStillFailedDuringTheReplay.ShouldBeTrue();
    [Fact] void should_hold_the_partition_while_events_are_unread() => _isHeldAfterStoppingEarly.ShouldBeTrue();
    [Fact] void should_settle_the_failure_when_the_replay_has_passed_it() => _failedPartitionsState.IsFailed(_partlyRead).ShouldBeFalse();
    [Fact] void should_release_the_partition() => _faultable.Persisted!.ReplayingPartitions.ShouldBeEmpty();
}
