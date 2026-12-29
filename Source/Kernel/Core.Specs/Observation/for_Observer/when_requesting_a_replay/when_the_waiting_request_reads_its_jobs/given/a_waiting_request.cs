// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.when_the_waiting_request_reads_its_jobs.given;

public class a_waiting_request : when_requesting_a_replay.given.an_unsubscribed_projection
{
    protected readonly JobId _job = JobId.New();
    protected ulong _epoch;

    async Task Establish()
    {
        await _observer.RequestReplay();
        _epoch = _stateStorage.State.ObserverWideClaim!.Epoch.Value;
    }

    protected void StorageSays(JobStatus? status)
    {
        IImmutableList<JobState> jobs = status is { } value
            ? ImmutableList.Create(new JobState
            {
                Id = _job,
                Status = value,
                Created = DateTimeOffset.UtcNow,
                Progress = new() { TotalSteps = 2 },
                Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown]) { OwnershipEpoch = _epoch }
            })
            : ImmutableList<JobState>.Empty;
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult(Catch<IImmutableList<JobState>>.Success(jobs)));
    }
}
