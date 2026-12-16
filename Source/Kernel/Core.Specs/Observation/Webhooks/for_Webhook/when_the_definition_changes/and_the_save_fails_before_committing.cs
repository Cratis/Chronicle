// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_the_save_fails_before_committing : given.a_webhook_grain_with_replay_on_definition_change
{
    INotifyWebhookDefinitionsChanged _subscriber;
    Exception? _error;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        _subscriber = Substitute.For<INotifyWebhookDefinitionsChanged>();
        await _grain.SubscribeDefinitionsChanged(_subscriber);
        _stateStorage.WriteStateAsync().Returns(Task.FromException(new TimeoutException()));
        _stateStorage.ReadStateAsync().Returns(_ =>
        {
            _stateStorage.State = _previousDefinition;
            return Task.CompletedTask;
        });
    }

    async Task Because() => _error = await Catch.Exception(() => _grain.SetDefinition(_definition));

    [Fact] void should_report_the_failure() => (_error is TimeoutException).ShouldBeTrue();

    [Fact]
    async Task should_keep_serving_the_previous_definition() => (await _grain.GetDefinition()).ShouldEqual(_previousDefinition);

    [Fact] void should_not_notify() => _subscriber.DidNotReceive().OnWebhookDefinitionsChanged();

    [Fact] void should_not_schedule_a_replay() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
