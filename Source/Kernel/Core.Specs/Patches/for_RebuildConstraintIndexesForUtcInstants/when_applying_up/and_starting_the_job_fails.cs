// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Cratis.Monads;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants.when_applying_up;

public class and_starting_the_job_fails : given.a_rebuild_constraint_indexes_for_utc_instants_patch
{
    static readonly EventSequenceId _otherSequence = "other-sequence";
    Exception? _exception;

    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("unique-value", [new("recorded", ["value"])])]));
        RegisterSchemas("recorded", DateTimePropertySchema);
        _eventSequences.GetEventSequences().Returns(Task.FromResult<IEnumerable<EventSequenceId>>([_otherSequence]));
        _jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.AllJobStepsFailedStarting)));
    }

    async Task Because() => _exception = await Cratis.Specifications.Catch.Exception(_patch.Up);

    [Fact] void should_leave_the_patch_pending() => _exception.ShouldBeOfExactType<ConstraintReindexNotAdmitted>();

    [Fact] async Task should_request_the_log_rebuild_even_when_the_other_sequence_was_refused() =>
        await _jobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(
            Arg.Is<ReindexConstraintsRequest>(_ => _.EventSequenceId == EventSequenceId.Log));
}
