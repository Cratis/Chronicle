// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_starting_steps_after_being_replaced : given.a_running_reactor_replay
{
    static readonly JobId _replacement = JobId.New();

    protected override ulong? OwnershipEpoch => 6;

    protected override ulong? ClaimEpochAtStart => 7;

    protected override bool StartIsExpectedToSucceed => false;

    protected override IEnumerable<JobState> OtherJobsForObserver =>
    [
        new()
        {
            Id = _replacement,
            Created = DateTimeOffset.UtcNow.AddHours(-1),
            Request = new ReplayObserverRequest(_request.ObserverKey, ObserverType.Reactor, []) { OwnershipEpoch = 7 }
        }
    ];

    async Task Because() => await _job.CompleteForTesting();

    [Fact] void should_not_dispatch_any_step() => Started.ShouldEqual(0);
    [Fact] async Task should_not_end_the_replacements_replay() => await _replayServiceClient.DidNotReceive().EndReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_report_to_the_observer() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_report_a_replay_outcome() => _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] async Task should_not_delete_the_replacement() => await _jobsManager.DidNotReceive().Delete(_replacement);
    [Fact] async Task should_not_begin_replay() => await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
}
