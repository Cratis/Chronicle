// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_live_rehearsal;

public class and_production_appended_since_its_last_event : given.an_event_sequence_in_a_live_rehearsal
{
    AppendResult _result;

    protected override void DescribeHistory()
    {
        _production.AddRange([EventAt(0UL), EventAt(1UL), EventAt(2UL), EventAt(3UL), EventAt(4UL, MergedFromTheRehearsal()), EventAt(5UL)]);
        _rehearsal.Add(EventAt(0UL, WatermarkedAt(2UL)));
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_copy_production_s_events_it_had_not_copied() => _copies.Select(_ => BranchProvenance.MirroredFrom(_.Causation)).ShouldContainOnly([new EventSequenceNumber(3UL), new EventSequenceNumber(5UL)]);
    [Fact] void should_not_copy_back_what_was_merged_from_the_rehearsal() => _copies.ShouldNotContain(_ => BranchProvenance.MirroredFrom(_.Causation) == new EventSequenceNumber(4UL));
    [Fact] void should_number_the_copies_after_the_rehearsal_s_last_event() => _copies.Select(_ => _.SequenceNumber).ShouldContainOnly([new EventSequenceNumber(1UL), new EventSequenceNumber(2UL)]);
    [Fact] void should_number_the_rehearsal_s_event_after_the_copies() => _result.SequenceNumber.ShouldEqual(new EventSequenceNumber(3UL));
    [Fact] void should_record_production_s_tail_it_copied_as_watermark() => BranchProvenance.WatermarkOf(_appendedCausation).ShouldEqual(new EventSequenceNumber(5UL));
}
