// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class a_second_overlapping_fence : given.an_event_sequence
{
    const string HeldSource = "held-by-first-merge";
    IReadOnlyCollection<EventSourceId> _held;
    AppendResult _append;

    async Task Establish() => await _eventSequence.FenceForMerge(Guid.NewGuid(), [HeldSource]);

    async Task Because()
    {
        _held = await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId, HeldSource]);
        _append = await AppendAnEvent();
    }

    [Fact] void should_report_the_held_source() => _held.ShouldContainOnly((EventSourceId)HeldSource);
    [Fact] void should_not_fence_the_other_requested_source() => _append.IsSuccess.ShouldBeTrue();
}
