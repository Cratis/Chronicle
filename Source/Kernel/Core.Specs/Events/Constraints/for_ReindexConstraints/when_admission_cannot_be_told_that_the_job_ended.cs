// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraints;

public class when_admission_cannot_be_told_that_the_job_ended : given.a_reindex_job
{
    async Task Because()
    {
        _admission.JobEnded(Arg.Any<JobId>(), Arg.Any<ReindexConstraintsRequest>())
            .Returns(_ => Task.FromException(new InvalidOperationException("Not reachable")));
        await _job.Start(new(EventSequenceId.Log, []));
    }

    [Fact] void should_tell_admission() => _admission.Received(1).JobEnded(_jobId, Arg.Any<ReindexConstraintsRequest>());
    [Fact] async Task should_still_complete_successfully() => (await ReadJobById())!.Status.ShouldEqual(JobStatus.CompletedSuccessfully);
}
