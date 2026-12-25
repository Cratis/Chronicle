// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing retry job fixture, wired to a real observer and a shared event sequence.
/// </summary>
public class a_retry_job_run : Jobs.for_RetryFailedPartition.given.a_retry_failed_partition_job
{
    public async Task Complete(IObserver observer, an_in_memory_event_sequence events, RetryFailedPartitionRequest request, JobStepResult step)
    {
        _observer = observer;
        events.Serve(_eventSequenceStorage);
        _stateStorage.State.Request = request;
        await _job.RecordStepForTesting(JobStepId.New(), step);
        await _job.Start(request);
    }
}
