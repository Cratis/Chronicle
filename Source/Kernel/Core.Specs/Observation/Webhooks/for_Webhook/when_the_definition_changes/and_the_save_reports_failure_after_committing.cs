// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_save_reports_failure_after_committing : given.a_webhook_grain_with_a_failing_definition_save
{
    Exception _failure;

    void Establish() => _namespacesGrain.GetAll().Returns([new("namespace")]);

    async Task Because() => _failure = await Catch.Exception(() => _grain.SetDefinition(_definition));

    [Fact] void should_not_fail() => _failure.ShouldBeNull();
    [Fact] Task should_notify_subscribers_once() => _subscriber.Received(1).OnWebhookDefinitionsChanged();
    [Fact] Task should_enter_evolution() => _namespacesGrain.Received(1).GetAll();
    [Fact] async Task should_serve_the_committed_definition() => (await _grain.GetDefinition()).ShouldEqual(_definition);
}
