// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_into_a_rehearsal;

public class and_production_appended : given.an_event_sequence_in_a_live_rehearsal
{
    protected override void DescribeHistory()
    {
        _production.AddRange([EventAt(0UL), EventAt(1UL), EventAt(2UL), EventAt(3UL)]);
        _rehearsal.AddRange([EventAt(0UL, WatermarkedAt(0UL)), EventAt(1UL, [BranchProvenance.ForMirror(1UL, DateTimeOffset.UnixEpoch)])]);
    }

    async Task Because() => await _eventSequence.MirrorOrigin();

    [Fact] void should_copy_from_after_the_last_copy() => _copies.Select(_ => BranchProvenance.MirroredFrom(_.Causation)).ShouldContainOnly([new EventSequenceNumber(2UL), new EventSequenceNumber(3UL)]);
    [Fact] void should_number_the_copies_after_the_rehearsal_s_last_event() => _copies.Select(_ => _.SequenceNumber).ShouldContainOnly([new EventSequenceNumber(2UL), new EventSequenceNumber(3UL)]);
    [Fact] void should_continue_numbering_after_the_copies() => _stateStorage.State.SequenceNumber.ShouldEqual(new EventSequenceNumber(4UL));
}
