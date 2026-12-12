// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Concepts.Branches.for_BranchProvenance;

public class when_recording : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");

    [Fact] void should_read_back_a_watermark() => BranchProvenance.WatermarkOf([BranchProvenance.ForWatermark(41UL, _now)]).ShouldEqual(new EventSequenceNumber(41UL));
    [Fact] void should_record_an_empty_origin_as_before_the_first_event() => BranchProvenance.WatermarkOf([BranchProvenance.ForWatermark(EventSequenceNumber.Unavailable, _now)]).ShouldEqual(EventSequenceNumber.BeforeFirst);
    [Fact] void should_find_no_watermark_when_none_was_recorded() => BranchProvenance.WatermarkOf([new Causation(_now, CausationType.Root, new Dictionary<string, string>())]).ShouldBeNull();
    [Fact] void should_read_back_where_a_merged_event_came_from() => BranchProvenance.MergedFrom([BranchProvenance.ForMerge(_scope, EventSequenceId.Log, 3UL, _now)]).ShouldEqual(_scope.ScopedNamespace);
    [Fact] void should_find_no_origin_for_an_event_that_was_not_merged() => BranchProvenance.MergedFrom([]).ShouldBeNull();
    [Fact] void should_keep_watermarks_when_causation_properties_are_omitted() => BranchProvenance.IsRetained(BranchProvenance.Watermark).ShouldBeTrue();
    [Fact] void should_keep_merges_when_causation_properties_are_omitted() => BranchProvenance.IsRetained(BranchProvenance.Merge).ShouldBeTrue();
    [Fact] void should_keep_mirrors_when_causation_properties_are_omitted() => BranchProvenance.IsRetained(BranchProvenance.Mirror).ShouldBeTrue();
    [Fact] void should_read_back_where_a_mirrored_event_came_from() => BranchProvenance.MirroredFrom([BranchProvenance.ForMirror(17UL, _now)]).ShouldEqual(new EventSequenceNumber(17UL));
    [Fact] void should_recognize_a_mirrored_event() => BranchProvenance.IsMirrored([BranchProvenance.ForWatermark(3UL, _now), BranchProvenance.ForMirror(17UL, _now)]).ShouldBeTrue();
    [Fact] void should_not_take_an_event_of_the_rehearsal_for_a_mirrored_one() => BranchProvenance.IsMirrored([BranchProvenance.ForWatermark(3UL, _now)]).ShouldBeFalse();
    [Fact] void should_find_no_origin_sequence_number_for_an_event_of_the_rehearsal() => BranchProvenance.MirroredFrom([BranchProvenance.ForWatermark(3UL, _now)]).ShouldBeNull();
}
