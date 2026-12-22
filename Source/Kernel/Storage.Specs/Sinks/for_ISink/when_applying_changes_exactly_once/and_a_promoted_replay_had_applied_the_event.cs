// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// The promoted documents hold what the replay applied, so its positions have to become the live ones with them.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_a_promoted_replay_had_applied_the_event<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _count;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        await _sink.BeginReplay(ReplayContext());
        await Increment("issue-1", 10);
        await _sink.EndReplay(ReplayContext());
    }

    async Task Because()
    {
        await Increment("issue-1", 10);
        _count = await StoredCount();
    }

    [Fact] public void should_not_apply_the_event_again() => _count.ShouldEqual(1);
}
