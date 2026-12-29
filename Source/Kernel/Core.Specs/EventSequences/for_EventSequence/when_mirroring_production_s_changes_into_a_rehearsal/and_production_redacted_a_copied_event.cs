// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_s_changes_into_a_rehearsal;

public class and_production_redacted_a_copied_event : given.a_rehearsal_holding_copies
{
    void Establish()
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["reason"] = "Wrong customer";
        var redacted = StoredAt(3UL);
        ProductionChanged(redacted with
        {
            Context = redacted.Context with { EventType = new EventType(GlobalEventTypes.Redaction, EventTypeGeneration.First) },
            Content = content
        });
    }

    async Task Because() => await MirrorChanges();

    [Fact] void should_redact_only_the_copy_of_the_event() => _redacted.Select(_ => _.SequenceNumber).ShouldEqual([new EventSequenceNumber(4UL)]);
    [Fact] void should_keep_it_a_copy_of_production_s_event() => BranchProvenance.MirroredFrom(_redacted[0].Causation).ShouldEqual(new EventSequenceNumber(3UL));
    [Fact] void should_revise_nothing() => _revised.ShouldBeEmpty();
    [Fact] void should_replay_the_projection_of_the_rehearsal() => _projection.Received(1).RequestReplay();
}
