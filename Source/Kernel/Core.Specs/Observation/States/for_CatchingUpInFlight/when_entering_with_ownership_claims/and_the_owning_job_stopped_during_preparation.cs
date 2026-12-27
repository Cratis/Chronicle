// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States.for_CatchingUpInFlight.when_entering_with_ownership_claims;

public class and_the_owning_job_stopped_during_preparation : given.a_catching_up_in_flight_state_with_ownership_claims
{
    void Establish()
    {
        const ulong stoppedEpoch = 10;
        _storedState = _storedState with
        {
            LastHandledEventSequenceNumber = 41UL, NextEventSequenceNumber = 42UL,
            InFlightPartitions = new HashSet<Key> { _partition },
            CatchingUpPartitions = new HashSet<Key> { _partition },
            PartitionClaims = [new(_partition, ClaimHolderKind.PartitionCatchUp, null, new(stoppedEpoch), 42UL, [])],
            OwnershipRevision = new(stoppedEpoch)
        };
        var request = new CatchUpObserverPartitionRequest(_observerKey, ObserverType.Reactor, _partition, 42UL, []) { OwnershipEpoch = stoppedEpoch };
        var stopped = PartitionCatchUpJob(request, JobStatus.Stopped);
        stopped.Progress = new() { TotalSteps = 1 };
        HasOutstandingJobs(stopped);
    }

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_restart_catch_up_from_the_saved_position() => _started.Single().FromSequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
}
