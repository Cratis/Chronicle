// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_starting_steps_after_being_replaced : given.a_running_reactor_replay
{
    static readonly JobId _replacement = JobId.New();

    protected override ulong? OwnershipEpoch => 6;

    protected override ulong? ClaimEpochAtStart => 7;

    protected override IEnumerable<JobState> OtherJobsForObserver =>
    [
        new()
        {
            Id = _replacement,
            Created = DateTimeOffset.UtcNow.AddHours(-1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = 7 }
        }
    ];

    [Fact] async Task should_not_delete_the_replacement() => await _jobsManager.DidNotReceive().Delete(_replacement);
    [Fact] async Task should_not_begin_replay() => await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
}
