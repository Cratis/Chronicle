// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_observer_is_not_yet_subscribed : given.a_webhook_grain_with_replay_on_definition_change
{
    IObserver _observer;
    int _calls;
    int _timersWhileWaiting;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        _observer = Substitute.For<IObserver>();
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            return ++_calls == 1
                ? new DefinitionChangeReplay(DefinitionChangeReplayOutcome.SubscriptionDoesNotMatch, JobId.NotSet, request.ChangeId)
                : new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId);
        });
        _silo.AddProbe(_ => _observer);
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();
        _timersWhileWaiting = _silo.TimerRegistry.NumberOfActiveTimers;
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_keep_waiting_for_the_subscription() => _timersWhileWaiting.ShouldEqual(1);
    [Fact] void should_ask_again_once_subscribed() => _calls.ShouldEqual(2);
    [Fact] void should_stop_waiting_once_the_replay_started() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
