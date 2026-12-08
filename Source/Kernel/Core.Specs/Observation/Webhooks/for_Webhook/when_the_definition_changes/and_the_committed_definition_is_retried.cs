// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_committed_definition_is_retried : given.a_webhook_grain_with_a_failing_definition_save
{
    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        await _grain.SetDefinition(_definition);
    }

    [Fact] Task should_notify_subscribers_exactly_once() => _subscriber.Received(1).OnWebhookDefinitionsChanged();
    [Fact] Task should_evolve_exactly_once() => _namespacesGrain.Received(1).GetAll();
}
