// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_into_a_rehearsal;

public class and_the_rehearsal_was_merged : given.an_event_sequence_in_a_live_rehearsal
{
    protected override void DescribeHistory()
    {
        _production.AddRange([EventAt(0UL), EventAt(1UL)]);
        _rehearsal.Add(EventAt(0UL, WatermarkedAt(0UL)));
        _rehearsalIsOpen = false;
    }

    async Task Because() => await _eventSequence.MirrorOrigin();

    [Fact] void should_copy_nothing_into_a_rehearsal_that_is_no_longer_open() => _copies.ShouldBeEmpty();
    [Fact] void should_not_read_production() => _productionLog.DidNotReceive().GetTailSequenceNumber();
}
