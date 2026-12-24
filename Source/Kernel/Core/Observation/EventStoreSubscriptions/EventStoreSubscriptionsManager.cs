// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.BroadcastChannel;
using Orleans.Providers;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreSubscriptionsManager"/>.
/// </summary>
/// <param name="localSiloDetails"><see cref="ILocalSiloDetails"/> for getting the local silo details.</param>
/// <param name="logger">The logger.</param>
/// <param name="storage">The <see cref="IStorage"/> whose observer definition registry holds the definitions of the subscriptions' observers.</param>
/// <param name="durableRecords">The <see cref="IDurableSubscriptionRecords"/> the health check reads instead of asking observers; without them every check asks the observer.</param>
[ImplicitChannelSubscription]
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.EventStoreSubscriptionsManager)]
public partial class EventStoreSubscriptionsManager(
    ILocalSiloDetails localSiloDetails,
    ILogger<EventStoreSubscriptionsManager> logger,
    IStorage storage,
    IDurableSubscriptionRecords? durableRecords = null) : Grain<EventStoreSubscriptionsState>, IEventStoreSubscriptionsManager, IOnBroadcastChannelSubscribed, IRemindable
{
    const string DiscoveryReminder = "event-store-subscriptions-discovery";
    const string SubscriptionReminderPrefix = "event-store-subscription-subscribe:";
    const string CleanupReminderPrefix = "event-store-subscription-cleanup:";
    static readonly TimeSpan _subscriptionReminderDelay = TimeSpan.FromMilliseconds(100);

    // The reminder is a safety net. A subscription is checked when it is added, when the grain activates, when a namespace
    // is added and when a source event store becomes available; the period only bounds how long a missed trigger stays unseen.
    // TODO(#6115): move this periodic check to the per-silo timer supervisor.
    static readonly TimeSpan _subscriptionReminderPeriod = TimeSpan.FromMinutes(15);

    readonly Dictionary<EventStoreSubscriptionId, HashSet<EventStoreNamespaceName>> _pendingRevocations = [];
    EventStoreName _targetEventStoreName = EventStoreName.NotSet;
    bool _historyApplies;

    /// <summary>
    /// Gets or sets the clock used to time legacy subscription polls.
    /// </summary>
    internal TimeProvider PollingTimeProvider { get; set; } = TimeProvider.System;

    IClusterReleases? Releases => ServiceProvider.GetService<IClusterReleases>();
    IEventStoreStorage TargetStorage => storage.GetEventStore(_targetEventStoreName);
    EventStoreSubscriptionObservers Observers => new(GrainFactory, storage, _targetEventStoreName);
    EventStoreSubscriptionHistory History => new(
        TargetStorage,
        ServiceProvider.GetService<IEventSerializer>(),
        Proof);

    IKernelEventProof? Proof => ServiceProvider.GetService<IOptions<ChronicleOptions>>()?.Value?.Authentication?.EnforceStoreEntitlements == true
        ? ServiceProvider.GetService<IKernelEventProof>()
        : null;

    /// <inheritdoc/>
    public Task Ensure() => Task.CompletedTask;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _targetEventStoreName = this.GetPrimaryKeyString();
        _historyApplies = EventStoreSubscriptionsFloor.IsReached(Releases);
        await DiscoverAndReconcile();
    }

    /// <inheritdoc/>
    public async Task Add(EventStoreSubscriptionDefinition definition)
    {
        await FollowReleaseFloor();
        if (_historyApplies)
        {
            await TryReconcile(definition.Identifier);
            return;
        }

        await PublishDelivered(definition);
    }

    /// <inheritdoc/>
    public async Task Remove(EventStoreSubscriptionId subscriptionId)
    {
        await FollowReleaseFloor();
        if (_historyApplies)
        {
            await TryReconcile(subscriptionId);
            return;
        }

        await Reconcile(subscriptionId, delivered: AsPublished(null));
    }

    /// <inheritdoc/>
    public async Task WaitUntilSubscribed(EventStoreSubscriptionId subscriptionId, TimeSpan timeout)
    {
        await FollowReleaseFloor();
        var namespaces = (await Observers.TargetNamespaces()).ToArray();
        var polling = new EventStoreSubscriptionPolling(PollingTimeProvider, timeout);

        // Legacy callers append before waiting, but hold this turn before the reactor can publish the definition.
        // Check the deadline after each look so the last wait still gets a readiness check.
        EventStoreSubscriptionDefinition? definition = null;
        do
        {
            if (await TryReconcile(subscriptionId, forLegacyWait: true))
            {
                definition = await TargetStorage.EventStoreSubscriptions.Get(subscriptionId);
                if (definition is not null && await IsLegacyRegistrationReady(definition, namespaces))
                {
                    logger.SubscriptionReadyForUse(subscriptionId);
                    return;
                }
            }
        }
        while (await polling.WaitToRetry());

        if (definition is null)
        {
            logger.SubscriptionDefinitionNotFoundWithinTimeout(subscriptionId, timeout);
            throw new TimeoutException($"Subscription '{subscriptionId}' was not registered within {timeout.TotalMilliseconds}ms");
        }

        logger.SubscriptionNotReadyWithinTimeout(subscriptionId, timeout);
        throw new TimeoutException($"Subscription '{subscriptionId}' did not become ready within {timeout.TotalMilliseconds}ms");
    }

    /// <inheritdoc/>
    public async Task SourceEventStoreAdded(EventStoreName sourceEventStore)
    {
        await FollowReleaseFloor();
        var pendingDefinitions = State.Subscriptions
            .Where(_ => CaseInsensitiveEventStoreNameComparer.Instance.Equals(_.SourceEventStore, sourceEventStore))
            .ToArray();

        if (pendingDefinitions.Length == 0)
        {
            return;
        }

        logger.SourceEventStoreBecameAvailable(sourceEventStore, pendingDefinitions.Length);

        foreach (var definition in pendingDefinitions)
        {
            try
            {
                await Reconcile(definition.Identifier);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.ErrorRefreshingForNewSourceEventStore(ex, definition.Identifier, sourceEventStore);
            }
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<EventStoreSubscriptionDefinition>> GetSubscriptionDefinitions() =>
        TargetStorage.EventStoreSubscriptions.GetAll();

    /// <inheritdoc/>
    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        var discovering = reminderName == DiscoveryReminder;
        await FollowReleaseFloor(discovering);
        if (discovering)
        {
            await DiscoverAndReconcile(fromReminder: true);
            return;
        }

        if (TryParseCleanupReminder(reminderName) is { } cleanup)
        {
            await RetryCleanup(reminderName, cleanup.Id, cleanup.Source);
            return;
        }

        if (!TryGetSubscriptionIdFromReminder(reminderName, out var subscriptionId))
        {
            return;
        }

        try
        {
            await Reconcile(subscriptionId, healthCheck: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorProcessingSubscriptionReminder(ex, subscriptionId);
        }
    }

    /// <inheritdoc/>
    public Task OnSubscribed(IBroadcastChannelSubscription streamSubscription)
    {
        var eventStore = streamSubscription.ChannelId.GetKeyAsString();
        if (_targetEventStoreName != eventStore) return Task.CompletedTask;

        streamSubscription.Attach<NamespaceAdded>(OnNamespaceAdded, OnError);
        return Task.CompletedTask;

        static Task OnError(Exception exception) => Task.CompletedTask;
    }

    async Task<bool> HasCurrentEventTypesWithoutFailing(EventStoreSubscriptionDefinition definition)
    {
        try
        {
            return await HasCurrentEventTypes(definition);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Gets whether the observer of a subscription in a namespace is subscribed, from its durable record when there is one.
    /// </summary>
    /// <param name="definition">The subscription definition.</param>
    /// <param name="namespaceName">The canonical namespace of the source event store.</param>
    /// <returns>True when subscribed; false when not, or when it cannot be told.</returns>
    /// <remarks>
    /// The record is written with the state of a subscribed observer and cleared when it unsubscribes, so reading it neither
    /// activates the observer nor, for a dormant one, wakes it. A missing record - an observer that has not subscribed yet,
    /// or one whose record is not written yet - falls back to asking the observer.
    /// </remarks>
    async Task<bool> IsKnownToBeSubscribed(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        try
        {
            if (durableRecords is { CanBeRelied: true } &&
                await durableRecords.Get(new ObserverKey(ObserverIdFor(definition), definition.SourceEventStore, namespaceName, EventSequenceId.Outbox)) is { Kind: Storage.Observation.ObserverSubscriptionKind.EventStoreSubscription })
            {
                return true;
            }

            return await Observers.IsEstablished(ObserverFor(definition, namespaceName), definition);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return false;
        }
    }

    async Task OnNamespaceAdded(NamespaceAdded added)
    {
        // This grain serves the event store the namespace was added to, so the subscriptions of other event stores
        // that observe this one as their source can attach to it now. It is not awaited: two event stores that
        // subscribe to each other would otherwise wait for one another.
        _ = NotifyTargetsOfSourceNamespace(_targetEventStoreName);

        await NamespaceSubscriptionSetup.Run(State.Subscriptions, ServiceProvider.GetService<ISubscriptionAdmission>(), definition => SubscribeIfNotSubscribed(definition, added.Namespace));
    }

    async Task RefreshSubscription(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var canonical = await CanonicalNamespaces(definition, namespaces);
        var refreshing = Task.WhenAll(canonical.Select(namespaceName => RefreshSubscription(definition, namespaceName)));
        try
        {
            await refreshing;
        }
        catch when (refreshing.Exception is { InnerExceptions.Count: > 1 } failures)
        {
            // The caller logs the failure once; carry every namespace's failure to it, not only the first.
            throw failures.Flatten();
        }
    }

    async Task RefreshSubscription(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        var observer = await GetObserver(definition, namespaceName);

        // A failure is logged once, by the caller that handles it - not here as well, which wrote every stack trace twice.
        try
        {
            if (await Observers.IsEstablished(observer, definition))
            {
                logger.SubscriptionAlreadyActive(definition.Identifier, namespaceName);
                return;
            }

            logger.Subscribing(definition.Identifier, namespaceName);
            await Subscribe(observer, definition);
            if (!await observer.IsSubscriptionEstablished())
            {
                throw new InvalidOperationException("The observer did not establish its event store subscription.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new EventStoreSubscriptionRefreshFailed(definition.Identifier, namespaceName, ex);
        }
    }

    /// <summary>
    /// Checks whether an observer's definition holds the event types and generation delivery the subscription has now.
    /// </summary>
    /// <param name="definition">The subscription definition.</param>
    /// <returns>True if the observer is up to date.</returns>
    /// <remarks>
    /// The observer of a subscription is subscribed with its event types listed, never to all events, so the event types
    /// it reports are the ones in its definition. Reading them from the registry costs no grain call.
    /// </remarks>
    async Task<bool> HasCurrentEventTypes(EventStoreSubscriptionDefinition definition)
    {
        var observerDefinition = await GetObserverDefinition(definition);
        var currentMode = observerDefinition.GenerationDelivery;
        if (currentMode != definition.GenerationDelivery)
        {
            return false;
        }

        var eventTypes = observerDefinition.EventTypes;
        return definition.GenerationDelivery == EventGenerationDelivery.Pinned
            ? eventTypes.ToHashSet().SetEquals(definition.EventTypes)
            : eventTypes.Select(eventType => eventType.Id).ToHashSet().SetEquals(definition.EventTypes.Select(eventType => eventType.Id));
    }

    async Task<bool> LegacyWaitNeedsHistory(EventStoreSubscriptionId id)
    {
        if (_historyApplies)
        {
            return false;
        }

        // The row can be older than the registration the caller committed. A row without a live registration is kept,
        // because an older silo publishes it before it appends, but it is not ready until the commit arrives.
        return await TargetStorage.EventStoreSubscriptions.Get(id) is null || (await History.Read(id)).Definition is not null;
    }

    async Task<bool> IsLegacyRegistrationReady(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var canonical = await CanonicalNamespaces(definition, namespaces);
        var results = await Task.WhenAll(canonical.Select(ns => CheckSubscriptionForNamespace(definition, ns)));
        if (!results.All(ready => ready))
        {
            return false;
        }

        try
        {
            // Commits and redactions need not wait for the manager's turn.
            var latest = await History.Read(definition.Identifier);
            return EventStoreSubscriptionCoverage.Matches(latest.Definition, definition);
        }
        catch (Exception ex)
        {
            logger.SubscriptionReconcileFailed(ex, definition.Identifier);
            return false;
        }
    }

    async Task<bool> CheckSubscriptionForNamespace(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        try
        {
            return await Observers.IsEstablished(ObserverFor(definition, namespaceName), definition);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorRefreshingSubscription(ex, definition.Identifier, namespaceName);
            return false;
        }
    }

    async Task NotifyTargetsOfSourceNamespace(EventStoreName sourceEventStore)
    {
        var targetEventStores = Array.Empty<EventStoreName>();
        try
        {
            targetEventStores = (await storage.GetEventStores()).Where(_ => _ != sourceEventStore).ToArray();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorNotifyingOfSourceNamespace(ex, EventStoreName.NotSet, sourceEventStore);
        }

        await Task.WhenAll(targetEventStores.Select(targetEventStore => NotifyTargetOfSourceNamespace(targetEventStore, sourceEventStore)));
    }

    async Task NotifyTargetOfSourceNamespace(EventStoreName targetEventStore, EventStoreName sourceEventStore)
    {
        try
        {
            await GrainFactory.GetGrain<IEventStoreSubscriptionsManager>(targetEventStore.Value).SourceEventStoreAdded(sourceEventStore);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorNotifyingOfSourceNamespace(ex, targetEventStore, sourceEventStore);
        }
    }

    async Task SubscribeIfNotSubscribed(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        var sourceNamespace = await GetSourceNamespace(definition, namespaceName);
        if (sourceNamespace is null)
        {
            if (SubscriptionObservation.Observes(namespaceName))
            {
                logger.NamespaceMissingInSource(definition.Identifier, namespaceName);
            }

            return;
        }

        var observer = ObserverFor(definition, sourceNamespace);
        logger.Subscribing(definition.Identifier, sourceNamespace);
        await Subscribe(observer, definition);
    }

    Task Subscribe(IObserver observer, EventStoreSubscriptionDefinition definition) =>
        definition.GenerationDelivery == EventGenerationDelivery.Pinned
            ? observer.SubscribeWithGenerationDelivery<IEventStoreSubscriptionObserverSubscriber>(
                ObserverType.External,
                definition.EventTypes.ToArray(),
                localSiloDetails.SiloAddress,
                definition.GenerationDelivery,
                _targetEventStoreName.Value,
                automatic: true)
            : observer.Subscribe<IEventStoreSubscriptionObserverSubscriber>(
                ObserverType.External,
                definition.EventTypes.ToArray(),
                localSiloDetails.SiloAddress,
                _targetEventStoreName.Value,
                automatic: true);

    async Task<bool> Unsubscribe(IEnumerable<EventStoreNamespaceName> namespaces, EventStoreSubscriptionDefinition definition)
    {
        logger.Unregistering(definition.Identifier);

        var canonical = await CanonicalNamespaces(definition, namespaces);
        var tasks = canonical.Select(namespaceName => UnsubscribeIfSubscribed(definition, namespaceName));
        return (await Task.WhenAll(tasks)).All(done => done);
    }

    async Task<bool> UnsubscribeIfSubscribed(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName) =>
        await UnsubscribeIfSubscribed(definition, await GetObserver(definition, namespaceName), namespaceName);

    async Task<bool> UnsubscribeIfSubscribed(EventStoreSubscriptionDefinition definition, IObserver observer, EventStoreNamespaceName namespaceName)
    {
        var subscription = await observer.GetSubscription();

        if (subscription.IsSubscribed)
        {
            logger.Unsubscribing(definition.Identifier, namespaceName);
            if (await observer.UnsubscribeIfInstallation(subscription.InstallationId))
            {
                return true;
            }

            // A newer installation may be a legitimate re-add. Only a fresh fold can decide whether to revoke it.
            if ((await observer.GetSubscription()).IsSubscribed)
            {
                logger.UnsubscribeSkippedBecauseInstallationChanged(definition.Identifier, namespaceName);
                return false;
            }
        }

        logger.AlreadyUnsubscribed(definition.Identifier, namespaceName);
        return true;
    }

    async Task<IEnumerable<EventStoreNamespaceName>> CanonicalNamespaces(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces) =>
        await Observers.CanonicalNamespaces(definition, namespaces);

    Task<EventStoreNamespaceName?> GetSourceNamespace(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName) =>
        Observers.GetSourceNamespace(definition, namespaceName);

    /// <summary>
    /// Unsubscribes every observer the source holds for a namespace this subscription does not observe.
    /// </summary>
    /// <param name="definition">The <see cref="EventStoreSubscriptionDefinition"/>.</param>
    /// <param name="namespaces">The namespaces of the target event store.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Revocation runs on add, activation and removal, derived from the observers that exist, never from what was
    /// observed before, so it covers restarts and legacy observers for names that can no longer be observed (a comma).
    /// Only a namespace the source already has is looked at: resolving an observer for any other would create it there.
    /// Failures are logged and tracked in memory; reminders retry only those namespaces, not every excluded namespace.
    /// </remarks>
    async Task RevokeUnobserved(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var failed = await FindFailedRevocations(definition, namespaces);
        _pendingRevocations.Remove(definition.Identifier);
        if (failed.Count > 0)
        {
            _pendingRevocations[definition.Identifier] = failed;
        }
    }

    async Task<HashSet<EventStoreNamespaceName>> FindFailedRevocations(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        HashSet<EventStoreNamespaceName> failed = [];
        var unobserved = namespaces.Where(name => !SubscriptionObservation.Observes(name)).ToArray();

        // A source that does not exist has no observer to revoke, and asking for its namespaces would create it.
        if (unobserved.Length == 0 || !await Observers.SourceIsRegistered(definition)) return failed;

        foreach (var name in unobserved)
        {
            if (!await TryRevoke(definition, name))
            {
                failed.Add(name);
            }
        }

        return failed;
    }

    async Task RetryPendingRevocations(EventStoreSubscriptionDefinition definition)
    {
        if (!_pendingRevocations.TryGetValue(definition.Identifier, out var pending))
        {
            return;
        }

        await RevokeUnobserved(definition, pending);
    }

    async Task<bool> TryRevoke(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        try
        {
            var canonical = await Observers.FindInRegisteredSource(definition, namespaceName);
            return canonical is null || await UnsubscribeIfSubscribed(definition, ObserverFor(definition, canonical), canonical);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorRevokingNamespace(ex, definition.Identifier, namespaceName);
            return false;
        }
    }

    async Task<IObserver> GetObserver(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        // The single place an observer on the source event store is resolved from a target namespace, and activating one
        // creates the namespace there. A namespace the definition does not observe, or the source does not have, must never get this far.
        // The names passed in were found in the source, so it is known to be registered.
        var sourceNamespace = (SubscriptionObservation.Observes(namespaceName) ? await Observers.FindInRegisteredSource(definition, namespaceName) : null)
            ?? throw new InvalidOperationException($"Subscription '{definition.Identifier}' cannot observe namespace '{namespaceName}': it is not observed or the source event store '{definition.SourceEventStore}' does not have it.");

        return ObserverFor(definition, sourceNamespace);
    }

    IObserver ObserverFor(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName) =>
        Observers.For(definition, namespaceName);

    ObserverId ObserverIdFor(EventStoreSubscriptionDefinition definition)
    {
        // The observer id must be unique per (source, target) event store. The subscription Identifier is only
        // the source store, so without the target here two target stores subscribing to the same source's
        // outbox would collide on one shared observer grain — the first-subscribed target wins and the second
        // is silently starved (IsSubscribed() short-circuits its Subscribe). Include the target
        // (_targetEventStoreName) so each subscriber gets its own outbox observer and delivery.
        return EventStoreSubscriptionObserverIds.For(definition.Identifier, _targetEventStoreName);
    }

    /// <summary>
    /// Gets the definition of the observer of a subscription from the observer definition registry.
    /// </summary>
    /// <param name="definition">The subscription definition.</param>
    /// <returns>The <see cref="Storage.Observation.ObserverDefinition"/>, empty - compatibility delivery with no event types - while the observer has not registered.</returns>
    /// <remarks>
    /// The definition is event-store-level data, so it is read from the registry rather than asked of an observer grain.
    /// </remarks>
    Task<Storage.Observation.ObserverDefinition> GetObserverDefinition(EventStoreSubscriptionDefinition definition) =>
        storage.GetEventStore(definition.SourceEventStore).Observers.Get(ObserverIdFor(definition));

    Task<IGrainReminder> ScheduleSubscriptionReminder(EventStoreSubscriptionId subscriptionId, TimeSpan? dueIn = null)
    {
        var reminderName = GetSubscriptionReminderName(subscriptionId);
        return this.RegisterOrUpdateReminder(reminderName, dueIn ?? _subscriptionReminderDelay, _subscriptionReminderPeriod);
    }

    async Task RemoveReminder(string reminderName)
    {
        var reminder = await this.GetReminder(reminderName);
        if (reminder is not null)
        {
            await this.UnregisterReminder(reminder);
        }
    }

    bool TryGetSubscriptionIdFromReminder(string reminderName, out EventStoreSubscriptionId subscriptionId)
    {
        if (!reminderName.StartsWith(SubscriptionReminderPrefix, StringComparison.Ordinal))
        {
            subscriptionId = EventStoreSubscriptionId.Unspecified;
            return false;
        }

        var id = reminderName[SubscriptionReminderPrefix.Length..];
        if (string.IsNullOrWhiteSpace(id))
        {
            subscriptionId = EventStoreSubscriptionId.Unspecified;
            return false;
        }

        subscriptionId = new EventStoreSubscriptionId(id);
        return true;
    }

    string GetSubscriptionReminderName(EventStoreSubscriptionId subscriptionId) => $"{SubscriptionReminderPrefix}{subscriptionId.Value}";
}
