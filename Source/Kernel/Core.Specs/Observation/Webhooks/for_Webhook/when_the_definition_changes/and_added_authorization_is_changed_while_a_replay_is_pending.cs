// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_added_authorization_is_changed_while_a_replay_is_pending : given.a_pending_replay_and_added_authorization
{
    WebhookDefinition _latest;

    async Task Establish() => _latest = await SetAuthorization(new BasicAuthorization("user", "other"), false);

    async Task Because() => await _silo.TimerRegistry.FireAllAsync();

    [Fact] void should_replay_only_for_the_latest_change() => _replayed.ShouldContainOnly(DefinitionChangeIdentity.For(_latest));
}
