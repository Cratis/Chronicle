// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_s_changes_into_a_rehearsal;

public class and_production_revised_a_copied_event : given.a_rehearsal_holding_copies
{
    static readonly EventHash _revisedHash = new("revised");

    void Establish()
    {
        var revised = StoredAt(4UL);
        ProductionChanged(revised with { Context = revised.Context with { Hash = _revisedHash } });
    }

    async Task Because() => await MirrorChanges();

    [Fact] void should_revise_only_the_copy_of_the_event() => _revised.Select(_ => _.SequenceNumber).ShouldEqual([new EventSequenceNumber(5UL)]);
    [Fact] void should_give_the_copy_production_s_revision() => _revised[0].Hash.ShouldEqual(_revisedHash);
    [Fact] void should_keep_it_a_copy_of_production_s_event() => BranchProvenance.MirroredFrom(_revised[0].Causation).ShouldEqual(new EventSequenceNumber(4UL));
    [Fact] void should_redact_nothing() => _redacted.ShouldBeEmpty();
    [Fact] void should_replay_the_projection_of_the_rehearsal() => _projection.Received(1).RequestReplay();
}
