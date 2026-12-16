// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.


namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_reload_after_a_failed_save_fails : given.a_webhook_grain_with_replay_on_definition_change
{
    readonly TimeoutException _writeFailure = new();
    Exception? _error;

    void Establish()
    {
        _stateStorage.WriteStateAsync().Returns(Task.FromException(_writeFailure));
        _stateStorage.ReadStateAsync().Returns(Task.FromException(new InvalidOperationException()));
    }

    async Task Because() => _error = await Catch.Exception(() => _grain.SetDefinition(_definition));

    [Fact] void should_report_the_original_failure() => Assert.Same(_writeFailure, _error);

    [Fact]
    async Task should_not_serve_the_unpersisted_definition() => (await _grain.GetDefinition()).ShouldEqual(_previousDefinition);
}
