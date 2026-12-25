// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing retry job fixture, wired to a real observer and a shared event sequence.
/// </summary>
public class a_retry_job_run : Jobs.for_RetryFailedPartition.given.a_retry_failed_partition_job
{
    public async Task Complete(IObserver observer, an_in_memory_event_sequence events, RetryFailedPartitionRequest request, JobStepResult step, Func<Task>? afterLastLookup = null)
    {
        _observer = observer;
        events.Serve(_eventSequenceStorage);
        if (afterLastLookup is not null)
        {
            // Looking for remaining events is the last thing the job asks the sequence before it reports to the observer.
            _eventSequenceStorage.GetNextSequenceNumberGreaterOrEqualThan(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>())
                .Returns(async call =>
                {
                    var next = events.NextFrom(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSourceId?>(2));
                    await afterLastLookup();
                    return next;
                });
        }

        _stateStorage.State.Request = request;
        await _job.RecordStepForTesting(JobStepId.New(), step);
        await _job.Start(request);
    }
}
