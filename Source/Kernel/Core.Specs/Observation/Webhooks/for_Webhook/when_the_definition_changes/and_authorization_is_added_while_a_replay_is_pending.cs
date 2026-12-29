// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_authorization_is_added_while_a_replay_is_pending : given.a_webhook_grain_with_replay_on_definition_change
{
    List<string> _replayed;

    async Task Establish()
    {
        _replayed = [];
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        var observer = Substitute.For<IObserver>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            _replayed.Add(request.ChangeId);
            return new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId);
        });
        _silo.AddProbe(_ => observer);
        await _grain.SetDefinition(_definition);
        await SetAuthorization(new BasicAuthorization("user", "value"), true);
    }

    [Fact]
    async Task should_still_replay_for_the_earlier_change()
    {
        await _silo.TimerRegistry.FireAllAsync();
        _replayed.ShouldContainOnly(DefinitionChangeIdentity.For(_definition));
    }

    [Fact]
    async Task should_replay_only_for_a_later_change_of_the_authorization()
    {
        var latest = await SetAuthorization(new BasicAuthorization("user", "other"), false);
        await _silo.TimerRegistry.FireAllAsync();
        _replayed.ShouldContainOnly(DefinitionChangeIdentity.For(latest));
    }

    async Task<WebhookDefinition> SetAuthorization(WebhookAuthorization authorization, bool added)
    {
        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(new WebhookDefinitionComparisonResult(WebhookDefinitionCompareResult.Different, new(false, false, false, true, false, false, false, false) { AuthorizationAdded = added }));
        var definition = _definition with { Target = _definition.Target with { Authorization = authorization } };
        await _grain.SetDefinition(definition);
        return definition;
    }
}
