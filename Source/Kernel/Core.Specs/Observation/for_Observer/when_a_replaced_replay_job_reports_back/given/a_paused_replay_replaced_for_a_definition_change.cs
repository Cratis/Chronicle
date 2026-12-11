// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replaced_replay_job_reports_back.given;

public class a_paused_replay_replaced_for_a_definition_change : an_observer_with_subscription
{
    protected static readonly JobId _earlierJob = JobId.New();
    protected static readonly JobId _replacementJob = JobId.New();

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
            Status = JobStatus.Stopped,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, []) { DefinitionChangeId = "the-earlier-change" }
        });
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replacementJob)));
        await _observer.ReplayForDefinitionChange(new("the-new-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));
    }
}
