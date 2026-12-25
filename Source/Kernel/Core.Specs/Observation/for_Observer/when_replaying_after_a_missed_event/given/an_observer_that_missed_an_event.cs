// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_after_a_missed_event.given;

public class an_observer_that_missed_an_event : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    void Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        _events.Append(43, partition.Value.ToString()!);

        // No failure is left, and the observer records event 43 as handled although no client ever received it.
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 43UL, NextEventSequenceNumber = 44UL };
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }
}
