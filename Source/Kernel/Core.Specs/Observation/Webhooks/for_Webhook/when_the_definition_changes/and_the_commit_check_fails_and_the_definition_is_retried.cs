// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_commit_check_fails_and_the_definition_is_retried : given.a_webhook_grain_with_a_failing_definition_save
{
    Exception _firstFailure;
    Exception _retryFailure;

    void Establish()
    {
        var calls = 0;
        _definitionComparer
            .Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(call => ++calls == 2
                ? throw new InvalidOperationException("compare failed")
                : new WebhookDefinitionComparisonResult(
                    call.ArgAt<WebhookDefinition>(1).Target.Url == call.ArgAt<WebhookDefinition>(2).Target.Url ? WebhookDefinitionCompareResult.Same : WebhookDefinitionCompareResult.Different,
                    null));
    }

    async Task Because()
    {
        _firstFailure = await Catch.Exception(() => _grain.SetDefinition(_definition));
        _retryFailure = await Catch.Exception(() => _grain.SetDefinition(_definition));
    }

    [Fact] void should_fail_the_first_attempt() => _firstFailure.ShouldNotBeNull();
    [Fact] void should_complete_the_retry() => _retryFailure.ShouldBeNull();
    [Fact] Task should_apply_the_effects_on_the_retry() => _subscriber.Received(1).OnWebhookDefinitionsChanged();
    [Fact] Task should_evolve_on_the_retry() => _namespacesGrain.Received(1).GetAll();
}
