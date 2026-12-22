// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

/// <summary>
/// The earlier release recorded what it applied to the replaced documents and to the replay under the same key.
/// </summary>
public class and_a_replay_begun_by_an_earlier_release_is_promoted : given.a_counter_written_by_an_earlier_release
{
    int _count;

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
        await Increment("issue-2", 11);
        _count = await LiveCount();
    }

    [Fact] void should_apply_the_event_the_replay_had_not_applied() => _count.ShouldEqual(2);
}
