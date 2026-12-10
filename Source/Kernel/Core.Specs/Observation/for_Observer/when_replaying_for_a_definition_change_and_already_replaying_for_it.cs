// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change_and_already_replaying_for_it : given.an_observer_with_subscription
{
    static readonly JobId _replayJob = JobId.New();
    DefinitionChangeReplay _result;

    async Task Establish()
    {
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
        await _observer.ReplayForDefinitionChange(new("the-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));
        HasOutstandingJobs(new JobState
        {
            Id = _replayJob,
            Status = JobStatus.Running,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, []) { DefinitionChangeId = "the-change" }
        });
    }

    async Task Because() => _result = await _observer.ReplayForDefinitionChange(
        new("the-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));

    [Fact] void should_report_it_is_already_replaying_for_the_change() => _result.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.AlreadyReplayingThisChange);
    [Fact] void should_return_the_running_replay_job() => _result.JobId.ShouldEqual(_replayJob);

    [Fact]
    async Task should_not_start_another_replay() =>
        await _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
