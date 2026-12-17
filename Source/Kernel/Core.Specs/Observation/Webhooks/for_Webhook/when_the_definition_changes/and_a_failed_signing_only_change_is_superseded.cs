// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_a_failed_signing_only_change_is_superseded : given.a_webhook_grain_with_replay_on_definition_change
{
    readonly List<string> _started = [];
    WebhookDefinition _signed;
    WebhookDefinition _retargeted;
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

        // Real comparison semantics: only the signing differs for the first change, the target for the second.
        var comparer = (IWebhookDefinitionComparer)_silo.ServiceProvider.GetService(typeof(IWebhookDefinitionComparer))!;
        comparer.Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>()).Returns(call =>
        {
            var first = call.ArgAt<WebhookDefinition>(1);
            var second = call.ArgAt<WebhookDefinition>(2);
            var signing = first.Signing != second.Signing;
            var target = first.Target.Url != second.Target.Url;
            return new WebhookDefinitionComparisonResult(
                signing || target ? WebhookDefinitionCompareResult.Different : WebhookDefinitionCompareResult.Same,
                new(target, false, false, false, false, false, false, false) { SigningChanged = signing });
        });

        _signed = _previousDefinition with { Signing = WebhookSigningMode.Ed25519 };
        _retargeted = _definition with { Signing = WebhookSigningMode.Ed25519 };
        _stateStorage.WriteStateAsync().Returns(_ => ++_writes == 1 ? Task.FromException(new TimeoutException()) : Task.CompletedTask);
        _stateStorage.ReadStateAsync().Returns(_ =>
        {
            _stateStorage.State = _signed;
            return Task.CompletedTask;
        });
        await Catch.Exception(() => _grain.SetDefinition(_signed));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_retargeted);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_still_evolve_for_the_delivery_change() => _started.ShouldContainOnly(DefinitionChangeIdentity.For(_retargeted));
}
