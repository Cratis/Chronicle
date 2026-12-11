// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_a_replacement_arrives_while_cleaning_up : given.a_running_reactor_replay
{
    static readonly JobId _older = JobId.New();
    static readonly JobId _replacement = JobId.New();

    protected override ulong? OwnershipEpoch => 6;

    protected override ulong? ClaimEpochAfterFirstRead => 7;

    protected override bool StartIsExpectedToSucceed => false;

    protected override IEnumerable<JobState> OtherJobsForObserver =>
    [
        new()
        {
            Id = _older,
            Created = DateTimeOffset.UtcNow.AddHours(-1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = 5 }
        },
        new()
        {
            Id = _replacement,
            Created = DateTimeOffset.UtcNow.AddHours(1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = 7 }
        }
    ];

    [Fact] async Task should_not_delete_the_replacement() => await _jobsManager.DidNotReceive().Delete(_replacement);
    [Fact] async Task should_not_delete_anything_else() => await _jobsManager.DidNotReceive().Delete(_older);
    [Fact] async Task should_not_begin_replay() => await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
    [Fact] void should_not_dispatch_any_step() => Started.ShouldEqual(0);
}
