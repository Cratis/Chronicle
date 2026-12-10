// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change_and_the_job_does_not_start : given.an_observer_with_subscription
{
    DefinitionChangeReplay _result;

    async Task Establish()
    {
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)));
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
    }

    async Task Because() => _result = await _observer.ReplayForDefinitionChange(
        new("the-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility));

    [Fact] void should_refuse_so_the_caller_recommends_a_replay() => _result.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.Refused);
    [Fact] void should_not_report_a_job() => _result.JobId.ShouldEqual(JobId.NotSet);
}
