// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_for_a_definition_change_and_the_subscription_does_not_match : given.an_observer_with_subscription
{
    DefinitionChangeReplay _result;

    async Task Establish() =>
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);

    async Task Because() => _result = await _observer.ReplayForDefinitionChange(
        new("the-change", [new EventTypeId("an-added-event-type")], false, EventGenerationDelivery.Compatibility));

    [Fact] void should_report_that_the_subscription_does_not_match() => _result.Outcome.ShouldEqual(DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch);
    [Fact] void should_not_be_replaying() => _stateStorage.State.RunningState.ShouldNotEqual(ObserverRunningState.Replaying);

    [Fact]
    async Task should_not_start_a_replay() =>
        await _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
