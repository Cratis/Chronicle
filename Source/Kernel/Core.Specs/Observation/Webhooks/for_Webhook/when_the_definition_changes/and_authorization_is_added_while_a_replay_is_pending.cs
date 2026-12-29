// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_authorization_is_added_while_a_replay_is_pending : given.a_pending_replay_and_added_authorization
{
    async Task Because() => await _silo.TimerRegistry.FireAllAsync();

    [Fact] void should_still_replay_for_the_earlier_change() => _replayed.ShouldContainOnly(DefinitionChangeIdentity.For(_definition));
}
