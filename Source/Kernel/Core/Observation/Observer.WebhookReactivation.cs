// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Observation.Webhooks;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const string WebhookReactivationReminderPrefix = "webhook-reactivate:";
    static readonly TimeSpan _minimumReactivationDelay = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _maximumReactivationDelay = TimeSpan.FromMinutes(10);
    bool _webhookReactivationArmed;

    static bool SubscribesDifferently(WebhookDefinition from, WebhookDefinition to) =>
        !from.EventTypes.ToHashSet().SetEquals(to.EventTypes) ||
        from.IsReplayable != to.IsReplayable ||
        from.GenerationDelivery != to.GenerationDelivery ||
        from.Target.Url != to.Target.Url ||
        TokenAuthorityOf(from) != TokenAuthorityOf(to);

    static Authority? TokenAuthorityOf(WebhookDefinition definition) =>
        definition.Target.Authorization.IsT2 ? definition.Target.Authorization.AsT2.Authority : null;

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
        await SubscribeToWebhookDefinition(definition, silo, new(definition, delay));

        if (!_webhookReactivationArmed) await UnregisterReminderNamed(reminderName);
    }

    Task SubscribeToWebhookDefinition(WebhookDefinition definition, SiloAddress silo, WebhookReactivationTick? tick = null) =>
        SubscribeToEventTypes<IWebhookObserverSubscriber>(
            ObserverType.External,
            definition.EventTypes,
            silo,
            subscriberArgs: definition.GenerationDelivery == EventGenerationDelivery.Pinned ? EventGenerationDelivery.Pinned : (object?)null,
            isReplayable: definition.IsReplayable,
            filters: null,
            generationDelivery: definition.GenerationDelivery,
            reactivationTick: tick);

    async Task<WebhookDefinition?> GetWebhookToReactivate(Guid lifecycleId) =>
        State.WebhookRetirement is null || State.AlertLifecycleId != lifecycleId ? null : await GetActiveStoredWebhook();

    async Task<WebhookDefinition?> GetActiveStoredWebhook()
    {
        var webhooks = storage.GetEventStore(_observerKey.EventStore).Webhooks;
        var webhookId = (WebhookId)_observerId.Value;
        if (!await webhooks.Has(webhookId)) return null;

        var definition = await webhooks.Get(webhookId);
        return definition.IsActive && definition.EventSequenceId == _observerKey.EventSequenceId ? definition : null;
    }

    async Task UnsubscribeWhenWebhookIsNoLongerActive()
    {
        if (await GetActiveStoredWebhook() is null) await Unsubscribe();
    }

    /// <summary>
    /// Checks, before the retirement is cleared, that the webhook the tick read is still the stored one.
    /// </summary>
    /// <param name="tick">The reminder tick that is reactivating the webhook.</param>
    /// <returns>True when the retirement can be cleared.</returns>
    /// <remarks>
    /// Validating the target takes a network call, during which the manager can save an update and skip this observer
    /// because it is still retired. A changed webhook stays retired and is retried; a removed or inactive one stays retired.
    /// </remarks>
    async Task<bool> ConfirmWebhookBeforeClearingRetirement(WebhookReactivationTick tick)
    {
        var current = await GetActiveStoredWebhook();
        if (current is not null && !SubscribesDifferently(tick.Definition, current)) return true;

        await Unsubscribe();
        if (current is not null) await ArmWebhookReactivation(new(State.AlertLifecycleId, _minimumReactivationDelay));
        return false;
    }

    /// <summary>
    /// Checks, after the retirement is cleared and before delivery resumes, for an update saved since the previous check.
    /// </summary>
    /// <param name="tick">The reminder tick that is reactivating the webhook.</param>
    /// <param name="silo">The silo to subscribe on.</param>
    /// <returns>True when the installed subscription can resume delivery.</returns>
    /// <remarks>
    /// The manager saves a definition before it asks whether this observer is retired. An update it skipped was therefore
    /// saved before the retirement was cleared and is read here, and a later one is subscribed by the manager itself.
    /// </remarks>
    async Task<bool> ConfirmWebhookAfterClearingRetirement(WebhookReactivationTick tick, SiloAddress silo)
    {
        var current = await GetActiveStoredWebhook();
        if (current is null)
        {
            await Unsubscribe();
            return false;
        }

        if (!SubscribesDifferently(tick.Definition, current)) return true;

        await SubscribeToWebhookDefinition(current, silo);
        return false;
    }

    readonly record struct PendingWebhookReactivation(Guid LifecycleId, TimeSpan Delay);

    sealed record WebhookReactivationTick(WebhookDefinition Definition, TimeSpan Delay);
}
