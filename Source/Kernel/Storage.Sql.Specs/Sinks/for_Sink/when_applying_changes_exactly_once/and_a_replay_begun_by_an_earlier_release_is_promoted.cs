// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>
/// The earlier release records live writes made during the replay under the same keys as the writes of the replay itself.
/// </summary>
public class and_a_replay_begun_by_an_earlier_release_is_promoted : given.a_counter_written_by_an_earlier_release
{
    int _count;
    long _positionsOfTheEarlierRelease;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        await Increment("issue-3", 12);
        await _sink.BeginReplay(ReplayContext());
        await Increment("issue-1", 10);
        await StorePositionsAsTheEarlierRelease();
        await _sink.LeaveReplay();
        await _sink.ResumeReplay(ReplayContext());
        await _sink.EndReplay(ReplayContext());
    }

    async Task Because()
    {
        _positionsOfTheEarlierRelease = await CountPositionsOfTheEarlierRelease();
        await Increment("issue-2", 11);
        _count = await LiveCount();
    }

    [Fact] void should_apply_the_event_the_replay_had_not_applied() => _count.ShouldEqual(2);
    [Fact] void should_leave_no_position_that_would_hide_an_event_after_a_rollback() => _positionsOfTheEarlierRelease.ShouldEqual(0L);
}
