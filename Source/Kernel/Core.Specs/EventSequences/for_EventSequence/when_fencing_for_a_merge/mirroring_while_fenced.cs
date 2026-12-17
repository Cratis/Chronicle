// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class mirroring_while_fenced : given.an_event_sequence_in_a_live_rehearsal
{
    protected override void DescribeHistory()
    {
        _production.AddRange([EventAt(0UL), EventAt(1UL)]);
        _rehearsal.Add(EventAt(0UL, WatermarkedAt(0UL)));
    }

    async Task Establish() => await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId]);
    async Task Because() => await _eventSequence.MirrorOrigin();

    [Fact] void should_not_copy_the_origin_event() => _copies.ShouldBeEmpty();
}
