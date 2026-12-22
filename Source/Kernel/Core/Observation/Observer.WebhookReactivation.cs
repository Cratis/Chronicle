// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Observation.Webhooks;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const string WebhookReactivationReminderPrefix = "webhook-reactivate:";
    static readonly TimeSpan _minimumReactivationDelay = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _maximumReactivationDelay = TimeSpan.FromMinutes(10);
    bool _webhookReactivationArmed;

    static bool TryGetReactivationLifecycle(string reminderName, out Guid lifecycleId)
    {
        lifecycleId = Guid.Empty;
        return reminderName.StartsWith(WebhookReactivationReminderPrefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(reminderName.AsSpan(WebhookReactivationReminderPrefix.Length), "N", out lifecycleId);
    }

    /// <summary>
    /// Registers the durable retry of an explicit registration whose target could not be validated.
    /// </summary>
    /// <param name="pending">The retirement the registration was for.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The grain identity binds the retry to the namespace and the name binds it to one retirement. A failure to
    /// register is not handled, so the registration is not acknowledged.
    /// </remarks>
    async Task ArmWebhookReactivation(PendingWebhookReactivation pending)
    {
        var reminderName = $"{WebhookReactivationReminderPrefix}{pending.LifecycleId:N}";
        await this.RegisterOrUpdateReminder(reminderName, pending.Delay, pending.Delay);
        _webhookReactivationArmed = true;
        logger.WebhookReactivationDeferred(pending.Delay);
    }

    async Task ReceiveWebhookReactivationReminder(string reminderName, Guid lifecycleId, TickStatus status)
    {
        if (_removed) return;

        var definition = await GetWebhookToReactivate(lifecycleId);
        if (definition is null)
        {
            await UnregisterReminderNamed(reminderName);
            return;
        }

        var delay = TimeSpan.FromTicks(Math.Clamp(status.Period.Ticks * 2, _minimumReactivationDelay.Ticks, _maximumReactivationDelay.Ticks));
        var silo = ServiceProvider.GetService<ILocalSiloDetails>()?.SiloAddress ?? SiloAddress.Zero;

        _webhookReactivationArmed = false;
        await SubscribeToEventTypes<IWebhookObserverSubscriber>(
            ObserverType.External,
            definition.EventTypes,
            silo,
            subscriberArgs: definition.GenerationDelivery == EventGenerationDelivery.Pinned ? EventGenerationDelivery.Pinned : (object?)null,
            isReplayable: definition.IsReplayable,
            filters: null,
            generationDelivery: definition.GenerationDelivery,
            reactivationDelay: delay);

        if (!_webhookReactivationArmed) await UnregisterReminderNamed(reminderName);
    }

    async Task<WebhookDefinition?> GetWebhookToReactivate(Guid lifecycleId)
    {
        if (State.WebhookRetirement is null || State.AlertLifecycleId != lifecycleId) return null;

        var webhooks = storage.GetEventStore(_observerKey.EventStore).Webhooks;
        var webhookId = (WebhookId)_observerId.Value;
        if (!await webhooks.Has(webhookId)) return null;

        var definition = await webhooks.Get(webhookId);
        return definition.IsActive && definition.EventSequenceId == _observerKey.EventSequenceId ? definition : null;
    }

    readonly record struct PendingWebhookReactivation(Guid LifecycleId, TimeSpan Delay);
}
