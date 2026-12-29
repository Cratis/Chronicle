// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

[PerFactSpecificationLifecycle]
public class and_replaying_them_stops_early : given.an_observer_with_an_unfinished_replay
{
    [Theory]
    [InlineData(20, 21)]
    [InlineData(null, 0)]
    public async Task should_leave_the_rest_to_a_retry_after_three_starts_without_progress(int? lastHandled, int firstUnread)
    {
        var from = (EventSequenceNumber)(ulong)firstUnread;
        OnlyUnreadPartition(lastHandled is { } handled ? (EventSequenceNumber)(ulong)handled : EventSequenceNumber.Unavailable);
        await EndReplayAndContinue();

        for (var start = 0; start < 3; start++)
        {
            _failedPartitionsState.IsFailed(_partlyRead).ShouldBeFalse();
            await LastContinuedReplayEnds(EventSequenceNumber.Unavailable);
        }

        _continued.Select(_ => _.Request.FromSequenceNumber).ShouldEqual([from, from, from]);
        _failedPartitionsState.TryGet(_partlyRead, out var failure).ShouldBeTrue();
        failure!.LastAttempt.SequenceNumber.ShouldEqual(from);
        failure.ReplayUpTo.ShouldEqual(_replayEnd);
        (await _observer.GetState()).ReplayingPartitions.ShouldNotContain(_partlyRead);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_go_on_after_the_last_handled_event(bool replayJobIsRemoved)
    {
        OnlyUnreadPartition(20UL);
        await EndReplayAndContinue();
        if (replayJobIsRemoved) _storedJobs.Remove(_replayJob);

        await LastContinuedReplayEnds(30UL);

        _continued.Select(_ => _.Request.FromSequenceNumber).ShouldEqual([(EventSequenceNumber)21UL, (EventSequenceNumber)31UL]);
        _continued[^1].Request.ToSequenceNumber.ShouldEqual(_replayEnd);
    }

    [Fact]
    public async Task should_not_deliver_them_as_new_when_the_end_of_the_replay_is_unknown()
    {
        OnlyUnreadPartition(20UL);
        await ReportEndOfReplay();
        _storedJobs.Remove(_replayJob);
        await RunTimers();

        _continued.ShouldBeEmpty();
        CheckDidNotStartCatchupJob();
        _failedPartitionsState.IsFailed(_partlyRead).ShouldBeTrue();
    }
}
