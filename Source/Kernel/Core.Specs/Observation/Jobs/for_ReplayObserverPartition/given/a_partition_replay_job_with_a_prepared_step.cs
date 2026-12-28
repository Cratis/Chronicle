// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Jobs.Stages;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition.given;

public class a_partition_replay_job_with_a_prepared_step : a_partition_replay_job
{
    protected IHandleEventsForPartition _step;

    void Establish()
    {
        _step = Substitute.For<IHandleEventsForPartition>();
        _step.Prepare(Arg.Any<object>(), Arg.Any<JobStepStage>()).Returns(Task.FromResult(Result<PrepareJobStepError>.Success()));
        _silo.AddProbe<IHandleEventsForPartition>(_ => _step);
        _job.PrepareSynchronouslyForTesting = true;
    }
}
