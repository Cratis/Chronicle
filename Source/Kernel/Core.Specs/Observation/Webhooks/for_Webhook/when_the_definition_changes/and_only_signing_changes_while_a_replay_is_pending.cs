// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_only_signing_changes_while_a_replay_is_pending : given.a_webhook_grain_with_replay_on_definition_change
{
    IObserver _observer;
    int _calls;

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

        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(new WebhookDefinitionComparisonResult(WebhookDefinitionCompareResult.Different, new(false, false, false, false, false, false, false, false) { SigningChanged = true }));
        await _grain.SetDefinition(_definition with { Signing = WebhookSigningMode.Ed25519 });
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_still_replay_for_the_delivered_definition() => _calls.ShouldEqual(2);
}
