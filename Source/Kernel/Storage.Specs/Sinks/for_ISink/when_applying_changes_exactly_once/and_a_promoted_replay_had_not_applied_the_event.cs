// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// The documents the event was applied to have been replaced, so their positions must not hide it from the promoted ones.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_a_promoted_replay_had_not_applied_the_event<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _count;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        await Increment("issue-3", 12);
        await _sink.BeginReplay(ReplayContext());
        await Increment("issue-1", 10);
        await _sink.EndReplay(ReplayContext());
    }

    async Task Because()
    {
        await Increment("issue-2", 11);
        _count = await LiveCount();
    }

    [Fact] public void should_apply_the_event() => _count.ShouldEqual(2);
}
