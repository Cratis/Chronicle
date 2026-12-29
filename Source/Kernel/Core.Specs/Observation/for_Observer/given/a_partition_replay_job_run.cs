// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing partition replay job fixture, wired to a real observer.
/// </summary>
public class a_partition_replay_job_run : Jobs.for_ReplayObserverPartition.given.a_partition_replay_job
{
    public async Task<HandleEventsForPartitionArguments> Prepare(ReplayObserverPartitionRequest request)
    {
        var steps = await _job.PrepareStepsForTesting(request);
        return (HandleEventsForPartitionArguments)steps[0].Request;
    }

    public async Task Conclude(IObserver observer, ReplayObserverPartitionRequest request, JobStepResult step)
    {
        _observer = observer;
        _stateStorage.State.Request = request;
        await _job.RecordStepForTesting(JobStepId.New(), step);
        await _job.CompleteForTesting();
    }
}
