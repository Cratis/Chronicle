// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_authorization_is_added_while_a_replay_is_pending : given.a_webhook_grain_with_replay_on_definition_change
{
    IObserver _observer;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        _observer = Substitute.For<IObserver>();
        _observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
            new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), call.Arg<DefinitionChangeReplayRequest>().ChangeId));
        _silo.AddProbe(_ => _observer);
        await _grain.SetDefinition(_definition);

        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(new WebhookDefinitionComparisonResult(WebhookDefinitionCompareResult.Different, new(false, false, false, true, false, false, false, false) { AuthorizationAdded = true }));
        await _grain.SetDefinition(_definition with { Target = _definition.Target with { Authorization = new BasicAuthorization("user", "value") } });
    }

    async Task Because() => await _silo.TimerRegistry.FireAllAsync();

    [Fact] async Task should_still_replay_once() => await _observer.Received(1).ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>());
}
