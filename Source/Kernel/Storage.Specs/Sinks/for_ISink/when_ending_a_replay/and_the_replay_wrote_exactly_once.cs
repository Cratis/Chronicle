// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_ending_a_replay;

/// <summary>
/// The promoted documents hold what the replay applied, so the replay's positions have to become the live ones with them.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_the_replay_wrote_exactly_once<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _countAfterRedelivery;
    int _countAfterNextEvent;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await _sink.BeginReplay(ReplayContext());
        await Increment("issue-1", 10);
        await Increment("issue-1", 11);
    }

    async Task Because()
    {
        await _sink.EndReplay(ReplayContext());
        await Increment("issue-1", 11);
        _countAfterRedelivery = await StoredCount();
        await Increment("issue-1", 12);
        _countAfterNextEvent = await StoredCount();
    }

    [Fact] public void should_not_apply_what_the_replay_applied_again() => _countAfterRedelivery.ShouldEqual(2);
    [Fact] public void should_apply_the_next_event() => _countAfterNextEvent.ShouldEqual(3);
}
