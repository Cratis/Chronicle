// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_earlier_replay_is_still_draining : given.a_webhook_grain_with_replay_on_definition_change
{
    IObserver _observer;
    int _calls;
    int _timersWhileDraining;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        _observer = Substitute.For<IObserver>();
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            return ++_calls == 1
                ? new DefinitionChangeReplay(DefinitionChangeReplayOutcome.ReplacingEarlierReplay, JobId.NotSet, request.ChangeId)
                : new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId);
        });
        _silo.AddProbe(_ => _observer);
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();
        _timersWhileDraining = _silo.TimerRegistry.NumberOfActiveTimers;
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_wait_for_the_earlier_replay_to_go() => _timersWhileDraining.ShouldEqual(1);
    [Fact] void should_start_the_replacement_once_it_has_gone() => _calls.ShouldEqual(2);
}
