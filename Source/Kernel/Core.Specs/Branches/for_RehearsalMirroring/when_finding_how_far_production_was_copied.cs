// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches.for_RehearsalMirroring;

public class when_finding_how_far_production_was_copied : Specification
{
    static AppendedEvent EventWith(params Causation[] causation) => new(
        EventContext.From("store", "tenant-a~staging", new EventType("e", EventTypeGeneration.First), EventSourceType.Default, "s", EventStreamType.All, EventStreamId.Default, 3UL, CorrelationId.New()) with { Causation = causation },
        new ExpandoObject());

    [Fact] void should_not_have_started_without_events() => RehearsalMirroring.MirroredThrough(null).ShouldBeNull();
    [Fact] void should_have_copied_up_to_the_watermark_of_the_rehearsal_s_last_event() => RehearsalMirroring.MirroredThrough(EventWith(BranchProvenance.ForWatermark(9UL, DateTimeOffset.UnixEpoch))).ShouldEqual(new EventSequenceNumber(9UL));
    [Fact] void should_have_copied_up_to_the_last_copy() => RehearsalMirroring.MirroredThrough(EventWith(BranchProvenance.ForMirror(12UL, DateTimeOffset.UnixEpoch))).ShouldEqual(new EventSequenceNumber(12UL));
    [Fact] void should_start_after_the_last_copied_event() => RehearsalMirroring.FirstToMirror(12UL).ShouldEqual(new EventSequenceNumber(13UL));
    [Fact] void should_start_at_the_first_event_when_production_had_none() => RehearsalMirroring.FirstToMirror(EventSequenceNumber.BeforeFirst).ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_not_copy_back_an_event_merged_from_the_rehearsal() =>
        RehearsalMirroring.ShouldMirror(EventWith(BranchProvenance.ForMerge(BranchScope.ForRehearsal("tenant-a", "Staging"), Concepts.EventSequences.EventSequenceId.Log, 1UL, DateTimeOffset.UnixEpoch)), BranchScope.ForRehearsal("tenant-a", "Staging")).ShouldBeFalse();
    [Fact] void should_copy_an_event_merged_from_another_rehearsal() =>
        RehearsalMirroring.ShouldMirror(EventWith(BranchProvenance.ForMerge(BranchScope.ForRehearsal("tenant-a", "Load"), Concepts.EventSequences.EventSequenceId.Log, 1UL, DateTimeOffset.UnixEpoch)), BranchScope.ForRehearsal("tenant-a", "Staging")).ShouldBeTrue();
}
