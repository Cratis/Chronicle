// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.given;

public class a_webhook_grain_with_a_failing_definition_save : a_webhook_grain_with_replay_on_definition_change
{
    protected readonly InvalidOperationException _writeFailure = new("save failed");
    protected INotifyWebhookDefinitionsChanged _subscriber;
    protected WebhookDefinition _persisted;
    bool _saveFailed;
    bool _reloadFailed;

    protected virtual bool FailReloadOnce => false;

    async Task Establish()
    {
        _persisted = _storage.State;
        _subscriber = Substitute.For<INotifyWebhookDefinitionsChanged>();
        await _grain.SubscribeDefinitionsChanged(_subscriber);

        // The same definition compares as unchanged once it has been persisted.
        _definitionComparer
            .Compare(Arg.Any<WebhookKey>(), Arg.Any<WebhookDefinition>(), Arg.Any<WebhookDefinition>())
            .Returns(call => new WebhookDefinitionComparisonResult(
                call.ArgAt<WebhookDefinition>(1).Target.Url == call.ArgAt<WebhookDefinition>(2).Target.Url ? WebhookDefinitionCompareResult.Same : WebhookDefinitionCompareResult.Different,
                null));

        // The first save commits and then reports failure; later saves succeed.
        _storage.WriteStateAsync().Returns(_ =>
        {
            _persisted = _storage.State;
            if (_saveFailed) return Task.CompletedTask;
            _saveFailed = true;
            return Task.FromException(_writeFailure);
        });
        _storage.ReadStateAsync().Returns(_ =>
        {
            if (FailReloadOnce && !_reloadFailed)
            {
                _reloadFailed = true;
                return Task.FromException(new InvalidOperationException("reload failed"));
            }

            _storage.State = _persisted;
            return Task.CompletedTask;
        });
    }
}
