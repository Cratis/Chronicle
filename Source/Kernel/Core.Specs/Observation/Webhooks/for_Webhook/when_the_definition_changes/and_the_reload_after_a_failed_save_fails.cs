// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_reload_after_a_failed_save_fails : given.a_webhook_grain_with_a_failing_definition_save
{
    Exception _failure;
    WebhookDefinition _definitionAfterFailure;
    WebhookDefinition _previous;

    protected override bool FailReloadOnce => true;

    async Task Because()
    {
        _previous = await _grain.GetDefinition();
        _failure = await Catch.Exception(() => _grain.SetDefinition(_definition));
        _definitionAfterFailure = await _grain.GetDefinition();
        await _grain.SetDefinition(_definition);
    }

    [Fact] void should_propagate_the_write_failure() => _failure.ShouldBeSame(_writeFailure);
    [Fact] void should_keep_the_previous_definition() => _definitionAfterFailure.ShouldEqual(_previous);
    [Fact] Task should_notify_subscribers_exactly_once_after_the_retry() => _subscriber.Received(1).OnWebhookDefinitionsChanged();
}
