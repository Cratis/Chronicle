// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Namespaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orleans.BroadcastChannel;
using Orleans.Providers;

namespace Cratis.Chronicle.Observation.Webhooks;

/// <summary>
/// Represents an implementation of <see cref="IWebhooks"/>.
/// </summary>
/// <param name="localSiloDetails"><see cref="ILocalSiloDetails"/> for getting the local silo details.</param>
/// <param name="logger">The logger.</param>
[ImplicitChannelSubscription]
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.WebhooksManager)]
public class Webhooks(
    ILocalSiloDetails localSiloDetails,
    ILogger<Webhooks> logger) : Grain<WebhooksState>, IWebhooks, IOnBroadcastChannelSubscribed, IRemindable
{
    const string SubscriptionReminderPrefix = "webhook-subscribe:";

    EventStoreName _eventStoreName = EventStoreName.NotSet;

    enum SubscriptionIntent
    {
        Update = 0,
        Automatic = 1,
        Registration = 2,
        Reminder = 3
    }

    /// <inheritdoc/>
    public Task Ensure() => Task.CompletedTask;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _eventStoreName = this.GetPrimaryKeyString();
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        var tasks = State.Webhooks.Select(definition => SetDefinitionAndSubscribe(namespaces, definition, SubscriptionIntent.Automatic));
        await Task.WhenAll(tasks);
    }

    /// <inheritdoc/>
    public async Task Add(WebhookDefinition definition)
    {
        var webhooks = State.Webhooks.ToList();
        webhooks.Add(definition);
        State.Webhooks = webhooks;
        await WriteStateAsync();

        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        await SetDefinitionAndSubscribe(namespaces, definition, SubscriptionIntent.Registration);
    }

    /// <inheritdoc/>
    public async Task<bool> HasGoneRetiredObservers(WebhookId webhookId) => (await GetGoneRetiredNamespaces(webhookId)).Any();

    /// <inheritdoc/>
    public async Task ReactivateAfterRegistration(WebhookId webhookId)
    {
        var definition = State.Webhooks.FirstOrDefault(_ => _.Identifier == webhookId);
        if (definition?.IsActive is not true) return;

        var namespaces = await GetGoneRetiredNamespaces(webhookId);
        await Task.WhenAll(namespaces.Select(namespaceName => SubscribeIfNotSubscribed(definition, namespaceName, SubscriptionIntent.Registration)));
    }

    /// <inheritdoc/>
    public async Task RetryReactivation(WebhookId webhookId, EventStoreNamespaceName namespaceName, Guid lifecycleId)
    {
        // Nothing receives the outcome of a one-way call, so a failure is only visible here. The observer asks again.
        try
        {
            var definition = State.Webhooks.FirstOrDefault(_ => _.Identifier == webhookId);
            if (definition?.IsActive is not true || Concepts.Branches.BranchScope.IsScoped(namespaceName)) return;

            var information = await GetObserver(definition, namespaceName).GetInformation();
            if (information?.State.WebhookRetirement is null || information.State.AlertLifecycleId != lifecycleId) return;

            await SubscribeIfNotSubscribed(definition, namespaceName, SubscriptionIntent.Registration);
        }
        catch (Exception exception)
        {
            logger.ReactivationRetryFailed(exception, webhookId, namespaceName);
        }
    }

    /// <inheritdoc/>
    public async Task Update(WebhookDefinition definition)
    {
        var webhooks = State.Webhooks.ToList();
        var index = webhooks.FindIndex(w => w.Identifier == definition.Identifier);
        if (index >= 0)
        {
            webhooks[index] = definition;
            State.Webhooks = webhooks;
            await WriteStateAsync();

            var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
            await SetDefinitionAndSubscribe(namespaces, definition);
        }
    }

    /// <inheritdoc/>
    public async Task Remove(WebhookId webhookId)
    {
        var webhooks = State.Webhooks.ToList();
        webhooks.RemoveAll(w => w.Identifier == webhookId);
        State.Webhooks = webhooks;
        await WriteStateAsync();

        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        await Unsubscribe(namespaces, webhookId);

        var key = new WebhookKey(webhookId, _eventStoreName);
        var webhook = GrainFactory.GetGrain<IWebhook>(key);
        await webhook.Remove();
    }

    /// <inheritdoc/>
    public async Task SetAuthorization(WebhookId webhookId, WebhookAuthorization authorization)
    {
        var webhooks = State.Webhooks.ToList();
        var index = webhooks.FindIndex(w => w.Identifier == webhookId);
        if (index >= 0)
        {
            var definition = webhooks[index];
            var updatedTarget = new WebhookTarget(definition.Target.Url, authorization, definition.Target.Headers);
            webhooks[index] = definition with { Target = updatedTarget };
            State.Webhooks = webhooks;
            await WriteStateAsync();

            var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
            await SetDefinitionAndSubscribe(namespaces, webhooks[index]);
        }
    }

    /// <inheritdoc/>
    public async Task SetEventTypes(WebhookId webhookId, IEnumerable<EventType> eventTypes)
    {
        var webhooks = State.Webhooks.ToList();
        var index = webhooks.FindIndex(w => w.Identifier == webhookId);
        if (index >= 0)
        {
            webhooks[index] = webhooks[index] with { EventTypes = eventTypes };
            State.Webhooks = webhooks;
            await WriteStateAsync();

            var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
            await SetDefinitionAndSubscribe(namespaces, webhooks[index]);
        }
    }

    /// <inheritdoc/>
    public async Task SetTargetUrl(WebhookId webhookId, WebhookTargetUrl targetUrl)
    {
        var webhooks = State.Webhooks.ToList();
        var index = webhooks.FindIndex(w => w.Identifier == webhookId);
        if (index >= 0)
        {
            var definition = webhooks[index];
            var updatedTarget = new WebhookTarget(targetUrl, definition.Target.Authorization, definition.Target.Headers);
            webhooks[index] = definition with { Target = updatedTarget };
            State.Webhooks = webhooks;
            await WriteStateAsync();

            var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
            await SetDefinitionAndSubscribe(namespaces, webhooks[index]);
        }
    }

    /// <inheritdoc/>
    public async Task SetTargetHeaders(WebhookId webhookId, IReadOnlyDictionary<string, string> headers)
    {
        var webhooks = State.Webhooks.ToList();
        var index = webhooks.FindIndex(w => w.Identifier == webhookId);
        if (index >= 0)
        {
            var definition = webhooks[index];
            var updatedTarget = new WebhookTarget(definition.Target.Url, definition.Target.Authorization, headers);
            webhooks[index] = definition with { Target = updatedTarget };
            State.Webhooks = webhooks;
            await WriteStateAsync();

            var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
            await SetDefinitionAndSubscribe(namespaces, webhooks[index]);
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<WebhookDefinition>> GetWebhookDefinitions() => Task.FromResult(State.Webhooks);

    /// <inheritdoc/>
    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (!TryGetWebhookIdFromReminder(reminderName, out var webhookId))
        {
            return;
        }

        var definition = State.Webhooks.FirstOrDefault(_ => _.Identifier == webhookId);
        if (definition is null)
        {
            await RemoveReminder(reminderName);
            return;
        }

        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        var retryDelay = TimeSpan.FromMinutes(Math.Clamp(status.Period.TotalMinutes * 2, 1, 10));
        if (await SetDefinitionAndSubscribe(namespaces, definition, SubscriptionIntent.Reminder, retryDelay: retryDelay))
        {
            await RemoveReminder(reminderName);
        }
    }

    /// <inheritdoc/>
    public Task OnSubscribed(IBroadcastChannelSubscription streamSubscription)
    {
        var eventStore = streamSubscription.ChannelId.GetKeyAsString();
        if (_eventStoreName != eventStore) return Task.CompletedTask;

        streamSubscription.Attach<NamespaceAdded>(OnNamespaceAdded, OnError);
        return Task.CompletedTask;

        static Task OnError(Exception exception) => Task.CompletedTask;
    }

    static async Task<bool> IsGoneRetired(IObserver observer) =>
        (await observer.GetInformation())?.State.WebhookRetirement is not null;

    Task OnNamespaceAdded(NamespaceAdded added) =>
        NamespaceSubscriptionSetup.Run(State.Webhooks, ServiceProvider.GetService<ISubscriptionAdmission>(), definition => SubscribeIfNotSubscribed(definition, added.Namespace));

    async Task<bool> SetDefinitionAndSubscribe(IEnumerable<EventStoreNamespaceName> namespaces, WebhookDefinition definition, SubscriptionIntent intent = SubscriptionIntent.Update, TimeSpan? retryDelay = null)
    {
        logger.SettingDefinition(definition.Identifier);
        var key = new WebhookKey(definition.Identifier, _eventStoreName);
        var webhook = GrainFactory.GetGrain<IWebhook>(key);
        await webhook.SetDefinition(definition);

        if (!definition.IsActive)
        {
            logger.NotActive(definition.Identifier);
            return true;
        }

        var tasks = namespaces.Select(namespaceName => SubscribeIfNotSubscribed(definition, namespaceName, intent, retryDelay));
        return (await Task.WhenAll(tasks)).All(established => established);
    }

    async Task Unsubscribe(IEnumerable<EventStoreNamespaceName> namespaces, WebhookId webhookId)
    {
        logger.Unregistering(webhookId);
        var key = new WebhookKey(webhookId, _eventStoreName);
        var webhook = GrainFactory.GetGrain<IWebhook>(key);
        var definition = await webhook.GetDefinition();

        var tasks = namespaces.Select(namespaceName => UnsubscribeIfSubscribed(definition, namespaceName));
        await Task.WhenAll(tasks);
    }

    async Task<IEnumerable<EventStoreNamespaceName>> GetGoneRetiredNamespaces(WebhookId webhookId)
    {
        var definition = State.Webhooks.FirstOrDefault(_ => _.Identifier == webhookId);
        if (definition is null) return [];

        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        var observers = await Task.WhenAll(namespaces.Where(namespaceName => !Concepts.Branches.BranchScope.IsScoped(namespaceName))
            .Select(async namespaceName => (Namespace: namespaceName, Information: await GetObserver(definition, namespaceName).GetInformation())));
        return observers.Where(observer => observer.Information?.State.WebhookRetirement is not null).Select(observer => observer.Namespace);
    }

    async Task<bool> SubscribeIfNotSubscribed(WebhookDefinition definition, EventStoreNamespaceName namespaceName, SubscriptionIntent intent = SubscriptionIntent.Update, TimeSpan? retryDelay = null)
    {
        // Webhooks reach systems outside the event store, so they stay on main: rehearsals and branches never call them.
        if (!definition.IsActive || Concepts.Branches.BranchScope.IsScoped(namespaceName))
        {
            return true;
        }

        var observer = GetObserver(definition, namespaceName);

        // A reminder tick must not trust this read. It interleaves, so a Subscribe whose caller timed out can still be
        // about to clear the retirement. Subscribing waits for that turn and leaves a retirement in place.
        if (intent != SubscriptionIntent.Reminder && await IsGoneRetired(observer))
        {
            if (intent != SubscriptionIntent.Registration) return true;

            // Subscribing clears the retirement, and can commit that without returning. Nothing else subscribes an
            // observer that is no longer retired, so the reminder must exist first. Its next tick ends it.
            var recovery = retryDelay ?? TimeSpan.FromMinutes(1);
            await this.RegisterOrUpdateReminder($"{SubscriptionReminderPrefix}{definition.Identifier}", recovery, recovery);
        }

        var automatic = intent is SubscriptionIntent.Automatic or SubscriptionIntent.Reminder;

        // Always call Subscribe — for [KeepAlive] grains the in-memory
        // subscription state can be stale after databases are dropped.
        logger.Subscribing(definition.Identifier, namespaceName);
        try
        {
            if (definition.GenerationDelivery == EventGenerationDelivery.Pinned)
            {
                await observer.SubscribeWithGenerationDelivery<IWebhookObserverSubscriber>(
                    ObserverType.External,
                    definition.EventTypes.ToArray(),
                    localSiloDetails.SiloAddress,
                    definition.GenerationDelivery,
                    subscriberArgs: EventGenerationDelivery.Pinned,
                    isReplayable: definition.IsReplayable,
                    reactivateRetired: !automatic,
                    automatic: automatic);
            }
            else
            {
                await observer.Subscribe<IWebhookObserverSubscriber>(
                    ObserverType.External,
                    definition.EventTypes.ToArray(),
                    localSiloDetails.SiloAddress,
                    isReplayable: definition.IsReplayable,
                    reactivateRetired: !automatic,
                    automatic: automatic);
            }
        }
        catch (ObserverServedByAnotherTransport)
        {
            logger.WaitingForConnectedClient(definition.Identifier, namespaceName);
            var retry = retryDelay ?? TimeSpan.FromMinutes(1);
            await this.RegisterOrUpdateReminder($"{SubscriptionReminderPrefix}{definition.Identifier}", retry, retry);
            return false;
        }

        if (!await observer.NeedsSubscriptionRecovery(EventTypeSet.From(definition.EventTypes))) return true;
        var delay = retryDelay ?? TimeSpan.FromMinutes(1);
        await this.RegisterOrUpdateReminder($"{SubscriptionReminderPrefix}{definition.Identifier}", delay, delay);
        return false;
    }

    async Task UnsubscribeIfSubscribed(WebhookDefinition definition, EventStoreNamespaceName namespaceName)
    {
        var observer = GetObserver(definition, namespaceName);
        var subscribed = await observer.IsSubscribed();

        if (subscribed)
        {
            logger.Unsubscribing(definition.Identifier, namespaceName);
            await observer.Unsubscribe();
            return;
        }
        logger.AlreadyUnsubscribed(definition.Identifier, namespaceName);
    }

    IObserver GetObserver(WebhookDefinition definition, EventStoreNamespaceName namespaceName) =>
        GrainFactory.GetGrain<IObserver>(new ObserverKey(definition.Identifier, _eventStoreName, namespaceName, definition.EventSequenceId));

    async Task RemoveReminder(string reminderName)
    {
        var reminder = await this.GetReminder(reminderName);
        if (reminder is not null)
        {
            await this.UnregisterReminder(reminder);
        }
    }

    bool TryGetWebhookIdFromReminder(string reminderName, out WebhookId webhookId)
    {
        if (!reminderName.StartsWith(SubscriptionReminderPrefix, StringComparison.Ordinal))
        {
            webhookId = WebhookId.Unspecified;
            return false;
        }

        var id = reminderName[SubscriptionReminderPrefix.Length..];
        if (string.IsNullOrWhiteSpace(id))
        {
            webhookId = WebhookId.Unspecified;
            return false;
        }

        webhookId = new WebhookId(id);
        return true;
    }
}
