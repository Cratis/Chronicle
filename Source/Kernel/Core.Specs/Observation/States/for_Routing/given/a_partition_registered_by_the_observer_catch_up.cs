// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States.for_Routing.given;

/// <summary>
/// The observer-wide catch-up registered the catching-up partition, and the observer-wide claim names that job.
/// </summary>
public class a_partition_registered_by_the_observer_catch_up : a_routing_state_with_partition_holds
{
    protected const ulong WideClaimEpoch = 7;
    protected JobId _observerCatchUpJob;

    void Establish()
    {
        _observerCatchUpJob = JobId.New();
        _storedState = _storedState with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, _observerCatchUpJob, WideClaimEpoch, 5UL, [])
        };
    }

    protected JobState ObserverCatchUpJob(ulong epoch, JobStatus status = JobStatus.Running) => new()
    {
        Id = _observerCatchUpJob,
        Status = status,
        Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, EventSequenceNumber.First, []) { OwnershipEpoch = epoch }
    };
}
