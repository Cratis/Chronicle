// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator;

[PerFactSpecificationLifecycle]
public class when_checking_what_pending_work_waits_for : given.a_coordinator
{
    void Establish() => _definitions = [Definition("A"), Definition("B")];

    [Theory]
    [InlineData(JobStatus.Stopped, true)]
    [InlineData(JobStatus.Removing, true)]
    [InlineData(JobStatus.Running, false)]
    [InlineData(JobStatus.PreparingJob, false)]
    async Task should_tell_jobs_that_can_finish_from_those_that_cannot(JobStatus status, bool expected)
    {
        Job(status, RequestFor(Definition("A", "old")));
        await _coordinator.Request(RequestFor(Definition("A")));
        _coordinator.IsWaitingOnlyForJobsThatCannotFinish.ShouldEqual(expected);
    }

    [Fact] async Task should_count_a_running_job_beside_a_stopped_one()
    {
        Job(JobStatus.Stopped, RequestFor(Definition("A", "old")));
        Job(JobStatus.Running, RequestFor(Definition("B", "old")));
        await _coordinator.Request(RequestFor(Definition("A"), Definition("B")));
        _coordinator.IsWaitingOnlyForJobsThatCannotFinish.ShouldBeFalse();
    }

    [Fact] async Task should_not_assume_anything_when_the_jobs_can_no_longer_be_read()
    {
        Job(JobStatus.Stopped, RequestFor(Definition("A", "old")));
        await _coordinator.Request(RequestFor(Definition("A")));
        _jobsCannotBeRead = true;
        await _coordinator.Poll();
        _coordinator.IsWaitingOnlyForJobsThatCannotFinish.ShouldBeFalse();
    }

    [Fact] async Task should_not_count_a_job_that_could_not_be_started()
    {
        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)));
        await _coordinator.Request(RequestFor(Definition("A")));
        _coordinator.IsWaitingOnlyForJobsThatCannotFinish.ShouldBeFalse();
    }
}
