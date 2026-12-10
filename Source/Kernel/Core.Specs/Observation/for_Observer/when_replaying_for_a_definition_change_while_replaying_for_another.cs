// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change_while_replaying_for_another : given.an_observer_with_subscription
{
    static readonly JobId _earlierJob = JobId.New();
    static readonly JobId _replacementJob = JobId.New();
    DefinitionChangeReplay _result;

    async Task Establish()
    {
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_earlierJob)));
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
        await _observer.ReplayForDefinitionChange(new("the-earlier-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));
        HasOutstandingJobs(new JobState
        {
            Id = _earlierJob,
            Status = JobStatus.Running,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, []) { DefinitionChangeId = "the-earlier-change" }
        });
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replacementJob)));
    }

    async Task Because() => _result = await _observer.ReplayForDefinitionChange(
        new("the-new-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));

    [Fact] void should_start_a_replay_for_the_new_change() => _result.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.Started);
    [Fact] void should_return_the_replacement_job() => _result.JobId.ShouldEqual(_replacementJob);
    [Fact] async Task should_stop_the_replay_for_the_earlier_change() => await _jobsManager.Received(1).Stop(_earlierJob);
    [Fact] async Task should_delete_the_replay_for_the_earlier_change() => await _jobsManager.Received(1).Delete(_earlierJob);

    [Fact]
    async Task should_stamp_the_replacement_with_the_new_change() =>
        await _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(
            Arg.Is<ReplayObserverRequest>(request => request.DefinitionChangeId == "the-new-change"));
}
