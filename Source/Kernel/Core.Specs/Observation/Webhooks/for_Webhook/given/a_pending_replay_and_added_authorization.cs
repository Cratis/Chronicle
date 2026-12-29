// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.given;

public class a_pending_replay_and_added_authorization : a_webhook_grain_with_replay_on_definition_change
{
    protected readonly List<string> _replayed = [];

    async Task Establish()
    {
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

    protected async Task<WebhookDefinition> SetAuthorization(WebhookAuthorization authorization, bool added)
    {
        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(new WebhookDefinitionComparisonResult(WebhookDefinitionCompareResult.Different, new(false, false, false, true, false, false, false, false) { AuthorizationAdded = added }));
        var definition = _definition with { Target = _definition.Target with { Authorization = authorization } };
        await _grain.SetDefinition(definition);
        return definition;
    }
}
