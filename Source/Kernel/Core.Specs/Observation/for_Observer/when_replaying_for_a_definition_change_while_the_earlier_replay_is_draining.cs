// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change_while_the_earlier_replay_is_draining : given.an_observer_with_subscription
{
    static readonly JobId _earlierJob = JobId.New();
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
            Status = JobStatus.Removing,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, []) { DefinitionChangeId = "the-earlier-change" }
        });

        // Deleting a job whose steps are still draining leaves it outstanding until they have finished.
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(Task.CompletedTask);
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because() => _result = await _observer.ReplayForDefinitionChange(
        new("the-new-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));

    [Fact] void should_report_that_it_is_replacing_the_earlier_replay() => _result.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.ReplacingEarlierReplay);
    [Fact] async Task should_stop_the_earlier_replay() => await _jobsManager.Received(1).Stop(_earlierJob);
    [Fact] async Task should_delete_the_earlier_replay() => await _jobsManager.Received(1).Delete(_earlierJob);

    [Fact]
    async Task should_not_start_the_replacement_until_the_earlier_replay_has_gone() =>
        await _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
