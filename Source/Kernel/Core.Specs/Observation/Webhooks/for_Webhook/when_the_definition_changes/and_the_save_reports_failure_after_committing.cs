// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_save_reports_failure_after_committing : given.a_webhook_grain_with_replay_on_definition_change
{
    INotifyWebhookDefinitionsChanged _subscriber;
    List<string> _started = [];
    int _writes;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        var observer = Substitute.For<IObserver>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            _started.Add(request.ChangeId);
            return new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId);
        });
        _silo.AddProbe(_ => observer);
        _subscriber = Substitute.For<INotifyWebhookDefinitionsChanged>();
        await _grain.SubscribeDefinitionsChanged(_subscriber);

        // The first write is stored, then reports failure; the reload finds the candidate.
        _stateStorage.WriteStateAsync().Returns(_ => ++_writes == 1 ? Task.FromException(new TimeoutException()) : Task.CompletedTask);
        _stateStorage.ReadStateAsync().Returns(_ =>
        {
            _stateStorage.State = _definition;
            return Task.CompletedTask;
        });
        await Catch.Exception(() => _grain.SetDefinition(_definition));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_notify_subscribers_once() => _subscriber.Received(1).OnWebhookDefinitionsChanged();

    [Fact] void should_replay_once_for_the_change() => _started.ShouldContainOnly(DefinitionChangeIdentity.For(_definition));
}
