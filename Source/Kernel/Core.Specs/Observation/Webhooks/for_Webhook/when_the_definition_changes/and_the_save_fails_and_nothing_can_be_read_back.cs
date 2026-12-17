// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_save_fails_and_nothing_can_be_read_back : given.a_webhook_grain_with_replay_on_definition_change
{
    void Establish() => _stateStorage.WriteStateAsync().Returns(Task.FromException(new TimeoutException()));

    async Task Because() => await Catch.Exception(() => _grain.SetDefinition(_definition));

    [Fact]
    async Task should_not_serve_the_unpersisted_definition() => (await _grain.GetDefinition()).ShouldEqual(_previousDefinition);
}
