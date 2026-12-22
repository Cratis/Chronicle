// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_leaving_a_replay;

/// <summary>
/// An abandoned replay never reached the live documents, so what it applied must neither hide an event from them nor let one in twice.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_events_are_redelivered<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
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
        await _sink.LeaveReplay();
        await Increment("issue-1", 10);
        _countAfterRedelivery = await StoredCount();
        await Increment("issue-1", 11);
        _countAfterNextEvent = await StoredCount();
    }

    [Fact] public void should_not_apply_what_the_live_read_model_holds_again() => _countAfterRedelivery.ShouldEqual(1);
    [Fact] public void should_apply_what_only_the_replay_had_applied() => _countAfterNextEvent.ShouldEqual(2);
}
