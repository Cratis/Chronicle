// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_live_rehearsal;

public class and_it_has_no_event_of_its_own_yet : given.an_event_sequence_in_a_live_rehearsal
{
    AppendResult _result;

    protected override void DescribeHistory() => _production.AddRange([EventAt(0UL), EventAt(1UL), EventAt(2UL)]);

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_copy_nothing_of_production() => _copies.ShouldBeEmpty();
    [Fact] void should_be_numbered_right_after_production_s_tail() => _result.SequenceNumber.ShouldEqual(new EventSequenceNumber(3UL));
    [Fact] void should_record_production_s_tail_as_watermark() => BranchProvenance.WatermarkOf(_appendedCausation).ShouldEqual(new EventSequenceNumber(2UL));
}
