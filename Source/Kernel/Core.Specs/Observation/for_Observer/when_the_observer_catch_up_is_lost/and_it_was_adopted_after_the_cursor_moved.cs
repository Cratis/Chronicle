// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_it_was_adopted_after_the_cursor_moved : given.an_existing_catch_up_that_started_before_the_cursor
{
    Task Establish() => CatchUpWithExistingJob(JobStatus.Running);

    Task Because() => LoseTheCatchUpAndRestart();

    [Fact] Task should_catch_up_from_where_the_adopted_job_started() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(request => request.Key == _partition && request.FromSequenceNumber == _from));
}
