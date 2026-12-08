// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Patches;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexes.when_applying_up;

public class and_an_equivalent_reindex_is_stopped : given.a_rebuild_constraint_indexes_patch
{
    readonly JobId _jobId = JobId.New();
    Exception? _error;

    void Establish()
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("SomeUniqueConstraint", [new("SomeEvent", ["SomeProperty"])])]));

        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList.Create(new JobState
        {
            Id = _jobId,
            Status = JobStatus.Stopped,
            Request = new ReindexConstraintsRequest(EventSequenceId.Log, [new("SomeUniqueConstraint", true, [ConstraintChangeType.IndexedPropertiesChanged])])
        }));
    }

    async Task Because() => _error = await Catch.Exception(_patch.Up);

    [Fact] void should_leave_the_patch_pending() => _error.ShouldBeOfExactType<ConstraintReindexNotAdmitted>();
    [Fact] void should_identify_the_blocking_job() => _error!.Message.ShouldContain(_jobId.ToString());
    [Fact] void should_identify_its_status() => _error!.Message.ShouldContain(nameof(JobStatus.Stopped));

    [Fact] async Task should_not_start_another_job() =>
        await _jobsManager.DidNotReceive().Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>());

    [Fact] async Task should_not_resume_the_stopped_job() => await _jobsManager.DidNotReceive().Resume(Arg.Any<JobId>());
}
