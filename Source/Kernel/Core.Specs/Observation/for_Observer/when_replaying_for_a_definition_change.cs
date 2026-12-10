// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change : given.an_observer_with_subscription
{
    static readonly JobId _replayJob = JobId.New();
    DefinitionChangeReplay _result;

    async Task Establish()
    {
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
    }

    async Task Because() => _result = await _observer.ReplayForDefinitionChange(
        new("the-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));

    [Fact] void should_report_the_replay_as_started() => _result.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.Started);
    [Fact] void should_return_the_started_replay_job() => _result.JobId.ShouldEqual(_replayJob);
    [Fact] void should_be_replaying() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Replaying);

    [Fact]
    async Task should_stamp_the_replay_with_the_definition_change() =>
        await _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(
            Arg.Is<ReplayObserverRequest>(request => request.DefinitionChangeId == "the-change"));
}
