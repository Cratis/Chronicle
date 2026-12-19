// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants.when_applying_up;

public class and_a_constraint_applies_to_another_event_sequence : given.a_rebuild_constraint_indexes_for_utc_instants_patch
{
    static readonly EventSequenceId _otherSequence = "other-sequence";

    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("unique-value", [new("recorded", ["value"])]) { EventSequences = [_otherSequence] }]));
        _eventSequences.GetEventSequences().Returns(Task.FromResult<IEnumerable<EventSequenceId>>([EventSequenceId.Log, _otherSequence]));
        RegisterSchemas("recorded", DateTimePropertySchema);
    }

    async Task Because() => await _patch.Up();

    [Fact] async Task should_reindex_the_governed_sequence() =>
        await _jobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(
            Arg.Is<ReindexConstraintsRequest>(_ => _.EventSequenceId == _otherSequence && _.Changes.Any(change => change.Name == "unique-value")));

    [Fact] async Task should_not_reindex_the_ungoverned_log() => await _jobsManager.DidNotReceive().Start<IReindexConstraints, ReindexConstraintsRequest>(
        Arg.Is<ReindexConstraintsRequest>(_ => _.EventSequenceId == EventSequenceId.Log));
}
