// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_starting_steps_beside_a_replaced_replay_created_later : given.a_running_reactor_replay
{
    static readonly JobId _replaced = JobId.New();

    protected override ulong? OwnershipEpoch => 7;

    protected override IEnumerable<JobState> OtherJobsForObserver =>
    [
        new()
        {
            Id = _replaced,
            Created = DateTimeOffset.UtcNow.AddHours(1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = 6 }
        }
    ];

    [Fact] async Task should_delete_the_replaced_replay() => await _jobsManager.Received(1).Delete(_replaced);
}
