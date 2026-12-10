// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class with_an_existing_namespace : given.a_webhook_grain_with_replay_on_definition_change
{
    IObserver _observer;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        _observer = Substitute.For<IObserver>();
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>())
            .Returns(call => new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), call.Arg<DefinitionChangeReplayRequest>().ChangeId));
        _silo.AddProbe(_ => _observer);
        await _grain.SetDefinition(_definition);
    }

    async Task Because() => await _silo.TimerRegistry.FireAllAsync();

    [Fact]
    async Task should_replay_the_namespace_observer_for_the_new_definition() =>
        await _observer.Received(1).ReplayForDefinitionChange(Arg.Is<DefinitionChangeReplayRequest>(request =>
            request.ChangeId == DefinitionChangeIdentity.For(_definition) &&
            request.GenerationDelivery == _definition.GenerationDelivery));

    [Fact] void should_dispose_the_replay_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
