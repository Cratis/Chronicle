// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

public class and_its_job_is_still_listed_as_running : given.a_partition_with_its_own_catch_up
{
    async Task Establish()
    {
        var request = _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>().Single(_ => _.Key == _waitingPartition);
        await StartObserverCatchUp();
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Success(
            [new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = request, Created = DateTimeOffset.UtcNow }]));
    }

    async Task Because()
    {
        await ReportThePartition();
        await ConcludeObserverCatchUp();
    }

    [Fact] void should_release_the_partition() => IsHeld.ShouldBeFalse();
}
