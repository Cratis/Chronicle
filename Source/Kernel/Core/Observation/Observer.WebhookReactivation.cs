// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const string WebhookReactivationReminderPrefix = "webhook-reactivate:";
    static readonly TimeSpan _minimumReactivationDelay = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _maximumReactivationDelay = TimeSpan.FromMinutes(10);

    bool _retirementClearingFailed;

    static string ReactivationReminderName(Guid lifecycleId) => $"{WebhookReactivationReminderPrefix}{lifecycleId:N}";

    static bool TryGetReactivationLifecycle(string reminderName, out Guid lifecycleId)
    {
        lifecycleId = Guid.Empty;
        return reminderName.StartsWith(WebhookReactivationReminderPrefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(reminderName.AsSpan(WebhookReactivationReminderPrefix.Length), "N", out lifecycleId);
    }

    /// <summary>
    /// Clears the webhook retirement, abandoning the activation if that fails.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A failed write does not tell whether it committed, so the state in memory can neither be trusted nor restored.
    /// </remarks>
    async Task ClearWebhookRetirement()
    {
        try
        {
            await BeginAlertLifecycle();
        }
        catch
        {
            _retirementClearingFailed = true;
            _snapshotWriteRejected = true;
            _subscription = ObserverSubscription.Unsubscribed;
            DeactivateOnIdle();
            throw;
        }
    }

    /// <summary>
    /// Registers the durable retry of an explicit registration whose target could not be validated.
    /// </summary>
    /// <param name="lifecycleId">The alert lifecycle of the retirement the registration was for.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The grain identity binds the retry to the namespace and the name binds it to one retirement. An armed reminder is
    /// left alone, so a retry that is still unresolvable does not reset its backoff. A failure to register is not handled,
    /// so the registration is not acknowledged.
    /// </remarks>
    async Task ArmWebhookReactivation(Guid lifecycleId)
    {
        var reminderName = ReactivationReminderName(lifecycleId);
        if (await this.GetReminder(reminderName) is not null) return;

        await this.RegisterOrUpdateReminder(reminderName, _minimumReactivationDelay, _minimumReactivationDelay);
        logger.WebhookReactivationDeferred(_minimumReactivationDelay);
    }

    /// <summary>
    /// Asks the webhooks manager to retry, for as long as the retirement's lifecycle is not over.
    /// </summary>
    /// <param name="reminderName">The name of the reminder that ticked.</param>
    /// <param name="lifecycleId">The alert lifecycle of the retirement the reminder belongs to.</param>
    /// <param name="status">The status of the tick.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The manager subscribes, so that the retry is serialized with updates and removals. The request can be lost
    /// without an error, so only the observer's own state ends the reminder.
    /// </remarks>
    async Task ReceiveWebhookReactivationReminder(string reminderName, Guid lifecycleId, TickStatus status)
    {
        if (!await IsAwaitingWebhookReactivation(lifecycleId))
        {
            await UnregisterReminderNamed(reminderName);
            return;
        }

        var delay = TimeSpan.FromTicks(Math.Clamp(status.Period.Ticks * 2, _minimumReactivationDelay.Ticks, _maximumReactivationDelay.Ticks));
        await this.RegisterOrUpdateReminder(reminderName, delay, delay);
        await GrainFactory.GetGrain<IWebhooks>(_observerKey.EventStore.Value)
            .RetryReactivation((WebhookId)_observerId.Value, _observerKey.Namespace, lifecycleId);
    }

    async Task<bool> IsAwaitingWebhookReactivation(Guid lifecycleId)
    {
        if (_removed || State.WebhookRetirement is null || State.AlertLifecycleId != lifecycleId) return false;

        var webhooks = storage.GetEventStore(_observerKey.EventStore).Webhooks;
        var webhookId = (WebhookId)_observerId.Value;
        if (!await webhooks.Has(webhookId)) return false;

        var definition = await webhooks.Get(webhookId);
        return definition.IsActive && definition.EventSequenceId == _observerKey.EventSequenceId;
    }
}
