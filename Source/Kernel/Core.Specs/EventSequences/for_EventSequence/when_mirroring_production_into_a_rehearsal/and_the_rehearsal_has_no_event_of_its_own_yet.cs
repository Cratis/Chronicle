// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_into_a_rehearsal;

public class and_the_rehearsal_has_no_event_of_its_own_yet : given.an_event_sequence_in_a_live_rehearsal
{
    protected override void DescribeHistory() => _production.AddRange([EventAt(0UL), EventAt(1UL)]);

    async Task Because() => await _eventSequence.MirrorOrigin();

    [Fact] void should_copy_nothing() => _copies.ShouldBeEmpty();
}
