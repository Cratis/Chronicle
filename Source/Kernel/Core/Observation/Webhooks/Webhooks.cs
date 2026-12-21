// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.Webhooks.Validation;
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
    const string ReactivationReminderPrefix = "webhook-reactivate:";

    EventStoreName _eventStoreName = EventStoreName.NotSet;

    enum SubscriptionIntent
    {
        Update = 0,
        Automatic = 1,
        Registration = 2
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

        var reminderName = $"{ReactivationReminderPrefix}{webhookId}";
        if (await ReactivateRetired(definition))
        {
            await RemoveReminder(reminderName);
        }
        else
        {
            await ScheduleReactivation(reminderName, webhookId, TimeSpan.FromMinutes(1));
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
        if (TryGetWebhookIdFromReminder(reminderName, ReactivationReminderPrefix, out var retiredWebhookId))
        {
            await RetryReactivation(reminderName, retiredWebhookId, status);
            return;
        }

        if (!TryGetWebhookIdFromReminder(reminderName, SubscriptionReminderPrefix, out var webhookId))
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
        var retryDelay = NextRetryDelay(status);
        if (await SetDefinitionAndSubscribe(namespaces, definition, SubscriptionIntent.Automatic, retryDelay: retryDelay))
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

    static TimeSpan NextRetryDelay(TickStatus status) => TimeSpan.FromMinutes(Math.Clamp(status.Period.TotalMinutes * 2, 1, 10));

    static async Task<bool> ShouldSkipRetiredObserver(IObserver observer, SubscriptionIntent intent) =>
        intent != SubscriptionIntent.Registration && (await observer.GetInformation())?.State.WebhookRetirement is not null;

    static bool TryGetWebhookIdFromReminder(string reminderName, string prefix, out WebhookId webhookId)
    {
        if (!reminderName.StartsWith(prefix, StringComparison.Ordinal))
        {
            webhookId = WebhookId.Unspecified;
            return false;
        }

        var id = reminderName[prefix.Length..];
        if (string.IsNullOrWhiteSpace(id))
        {
            webhookId = WebhookId.Unspecified;
            return false;
        }

        webhookId = new WebhookId(id);
        return true;
    }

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

    async Task RetryReactivation(string reminderName, WebhookId webhookId, TickStatus status)
    {
        var definition = State.Webhooks.FirstOrDefault(_ => _.Identifier == webhookId);
        if (definition?.IsActive is not true || await ReactivateRetired(definition))
        {
            await RemoveReminder(reminderName);
            return;
        }

        await ScheduleReactivation(reminderName, webhookId, NextRetryDelay(status));
    }

    async Task<bool> ReactivateRetired(WebhookDefinition definition)
    {
        var namespaces = await GetGoneRetiredNamespaces(definition.Identifier);
        if (!namespaces.Any()) return true;

        await Task.WhenAll(namespaces.Select(namespaceName => SubscribeIfNotSubscribed(definition, namespaceName, SubscriptionIntent.Registration)));
        if (!(await GetGoneRetiredNamespaces(definition.Identifier)).Any()) return true;

        // Only the observer can clear retirement. Check why the reactivation may still be pending.
        var targetPolicy = ServiceProvider.GetRequiredService<IWebhookTargetPolicy>();
        var validation = await targetPolicy.EvaluateForDelivery(definition.Target.Url, _eventStoreName);
        if (validation.IsAllowed && definition.Target.Authorization.IsT2)
        {
            validation = await targetPolicy.EvaluateForDelivery(definition.Target.Authorization.AsT2.Authority, _eventStoreName);
        }

        if (!validation.IsAllowed && !validation.IsIndeterminate)
        {
            logger.ReactivationAbandoned(definition.Identifier);
            return true;
        }

        return false;
    }

    async Task ScheduleReactivation(string reminderName, WebhookId webhookId, TimeSpan delay)
    {
        await this.RegisterOrUpdateReminder(reminderName, delay, delay);
        logger.ReactivationDeferred(webhookId, delay);
    }

    async Task<bool> SubscribeIfNotSubscribed(WebhookDefinition definition, EventStoreNamespaceName namespaceName, SubscriptionIntent intent = SubscriptionIntent.Update, TimeSpan? retryDelay = null)
    {
        // Webhooks reach systems outside the event store, so they stay on main: rehearsals and branches never call them.
        if (!definition.IsActive || Concepts.Branches.BranchScope.IsScoped(namespaceName))
        {
            return true;
        }

        var observer = GetObserver(definition, namespaceName);

        if (await ShouldSkipRetiredObserver(observer, intent)) return true;
        var automatic = intent == SubscriptionIntent.Automatic;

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
}
