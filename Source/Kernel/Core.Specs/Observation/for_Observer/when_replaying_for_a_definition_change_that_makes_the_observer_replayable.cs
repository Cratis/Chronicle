// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change_that_makes_the_observer_replayable : given.an_observer_with_subscription
{
    static readonly JobId _replayJob = JobId.New();
    static readonly DefinitionChangeReplayRequest _request = new("the-change", [EventType.Unknown.Id], false, EventGenerationDelivery.Compatibility, IsReplayable: true);
    DefinitionChangeReplay _whileNotReplayable;
    DefinitionChangeReplay _onceResubscribed;

    async Task Establish()
    {
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero, isReplayable: false);
    }

    async Task Because()
    {
        _whileNotReplayable = await _observer.ReplayForDefinitionChange(_request);
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero, isReplayable: true);
        _onceResubscribed = await _observer.ReplayForDefinitionChange(_request);
    }

    [Fact] void should_ask_to_retry_while_still_subscribed_as_not_replayable() => _whileNotReplayable.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch);
    [Fact] void should_replay_once_resubscribed_as_replayable() => _onceResubscribed.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.Started);
}
