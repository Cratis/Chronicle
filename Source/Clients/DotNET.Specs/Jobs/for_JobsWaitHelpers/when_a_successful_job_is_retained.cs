// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Jobs.for_JobsWaitHelpers;

public class when_a_successful_job_is_retained : Specification
{
    readonly IJobs _jobs = Substitute.For<IJobs>();

    void Establish()
    {
        var store = Substitute.For<IEventStore>();
        Job[] running = [new(store) { Status = JobStatus.Running }];
        Job[] retained = [new(store) { Status = JobStatus.CompletedSuccessfully }];
        _jobs.GetJobs().Returns(running, retained);
    }

    Task Because() => _jobs.WaitForJobsToDrainSuccessfully();

    [Fact] void should_treat_the_retained_job_as_drained() => _jobs.Received(2).GetJobs();
}
