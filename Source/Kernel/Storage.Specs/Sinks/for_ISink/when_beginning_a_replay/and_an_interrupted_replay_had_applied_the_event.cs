// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_beginning_a_replay;

/// <summary>
/// An event applied before an interrupted replay must be applied once when the replay begins again.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_an_interrupted_replay_had_applied_the_event<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    int _interruptedCount;
    int _rebuiltCount;

    async Task Establish()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        await _sink.BeginReplay(ReplayContext());
        await Increment("issue-1", 10);
        await _sink.FlushBulk();
        _interruptedCount = await StoredCount();
    }

    async Task Because()
    {
        await _sink.BeginReplay(ReplayContext());
        await Increment("issue-1", 10);
        await _sink.FlushBulk();
        await Increment("issue-1", 10);
        await _sink.EndReplay(ReplayContext());
        _rebuiltCount = await StoredCount();
    }

    [Fact]
    public void should_apply_the_same_event_once_in_the_new_replay()
    {
        _interruptedCount.ShouldEqual(1);
        _rebuiltCount.ShouldEqual(1);
    }
}
