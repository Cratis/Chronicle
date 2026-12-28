// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class retaking_a_lapsed_merge_fence : given.a_sequence_with_a_merge_fence
{
    IReadOnlyCollection<EventSourceId> _retake;
    IReadOnlyCollection<EventSourceId> _other;
    IReadOnlyCollection<EventSourceId> _afterMemoryExpires;

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(5));
        _retake = await _eventSequence.FenceForMerge(_token, [_eventSourceId]);
        _other = await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId]);
        _clock.Advance(TimeSpan.FromMinutes(5));
        _afterMemoryExpires = await _eventSequence.FenceForMerge(_token, [_eventSourceId]);
    }

    [Fact] void should_report_the_source_held_to_the_lapsed_token() => _retake.ShouldContainOnly(_eventSourceId);
    [Fact] void should_forget_the_lapsed_token_after_one_lease() => _afterMemoryExpires.ShouldBeEmpty();
    [Fact] void should_leave_the_source_available_to_a_different_token() => _other.ShouldBeEmpty();
}
