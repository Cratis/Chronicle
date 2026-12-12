// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
    const string SubscriptionReminderPrefix = "event-store-subscription-subscribe:";
    static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(10);
    static readonly TimeSpan _subscriptionReminderDelay = TimeSpan.FromMilliseconds(100);

    // The reminder is a safety net. A subscription is checked when it is added, when the grain activates, when a namespace
    // is added and when a source event store becomes available; the period only bounds how long a missed trigger stays unseen.
    // TODO(#6115): move this periodic check to the per-silo timer supervisor.
    static readonly TimeSpan _subscriptionReminderPeriod = TimeSpan.FromMinutes(15);

    readonly Dictionary<EventStoreSubscriptionId, HashSet<EventStoreNamespaceName>> _pendingRevocations = [];
    EventStoreName _targetEventStoreName = EventStoreName.NotSet;

    /// <inheritdoc/>
    public Task Ensure() => Task.CompletedTask;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _targetEventStoreName = this.GetPrimaryKeyString();
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_targetEventStoreName).GetAll();
        var tasks = State.Subscriptions.Select(definition => EnsureSubscriptionOnActivationWithoutFailing(definition, namespaces));
        await Task.WhenAll(tasks);
    }

    /// <inheritdoc/>
    public async Task Add(EventStoreSubscriptionDefinition definition)
    {
        // A committed registration supersedes every pending reservation of the subscription. It widens the committed
        // definition, never the provisional one a reservation put in its place, so reserved-only types do not survive it.
        var widened = WidenAgainstCommitted(definition);
        _reservations.Remove(definition.Identifier);
        await Apply(widened);
    }

    /// <inheritdoc/>
    public Task Remove(EventStoreSubscriptionId subscriptionId)
    {
        _reservations.Remove(subscriptionId);
        return RemoveDefinition(subscriptionId);
    }

    /// <inheritdoc/>
    public async Task WaitUntilSubscribed(EventStoreSubscriptionId subscriptionId, TimeSpan timeout)
    {
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_targetEventStoreName).GetAll();
        var namespacesToWaitFor = namespaces.ToList();

        var deadline = DateTime.UtcNow + timeout;

        // The subscription definition is written by the EventStoreSubscriptionsReactor reacting to the
        // EventStoreSubscriptionAdded event. That reactor processes asynchronously, so the definition may
        // not yet be in State.Subscriptions when this method is called immediately after appending the event.
        // Poll until the definition appears in state before proceeding to check IsSubscribed.
        EventStoreSubscriptionDefinition? definition;
        do
        {
            definition = State.Subscriptions.FirstOrDefault(s => s.Identifier == subscriptionId);
        }
        while (definition is null && await WaitToRetry(deadline));

        if (definition is null)
        {
            logger.SubscriptionDefinitionNotFoundWithinTimeout(subscriptionId, timeout);
            throw new TimeoutException($"Subscription '{subscriptionId}' was not registered within {timeout.TotalMilliseconds}ms");
        }

        namespacesToWaitFor = (await CanonicalNamespaces(definition, namespacesToWaitFor)).ToList();
        bool isReady;
        do
        {
            var results = await Task.WhenAll(namespacesToWaitFor.Select(ns => CheckSubscriptionForNamespace(definition, ns)));
            isReady = results.All(r => r);
        }
        while (!isReady && await WaitToRetry(deadline));

        if (isReady)
        {
            logger.SubscriptionReadyForUse(subscriptionId);
            return;
        }

        logger.SubscriptionNotReadyWithinTimeout(subscriptionId, timeout);
        throw new TimeoutException($"Subscription '{subscriptionId}' did not become ready within {timeout.TotalMilliseconds}ms");
    }

    /// <inheritdoc/>
    public async Task SourceEventStoreAdded(EventStoreName sourceEventStore)
    {
        var pendingDefinitions = State.Subscriptions
            .Where(_ => _.SourceEventStore == sourceEventStore)
            .ToArray();

        if (pendingDefinitions.Length == 0)
        {
            return;
        }

        logger.SourceEventStoreBecameAvailable(sourceEventStore, pendingDefinitions.Length);

        var namespaces = await GrainFactory.GetGrain<INamespaces>(_targetEventStoreName).GetAll();
        foreach (var definition in pendingDefinitions)
        {
            try
            {
                await RefreshSubscription(definition, namespaces);
            }
            catch (Exception ex)
            {
                logger.ErrorRefreshingForNewSourceEventStore(ex, definition.Identifier, sourceEventStore);
            }
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<EventStoreSubscriptionDefinition>> GetSubscriptionDefinitions() =>
        Task.FromResult(State.Subscriptions);

    /// <inheritdoc/>
    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        if (!TryGetSubscriptionIdFromReminder(reminderName, out var subscriptionId))
        {
            return;
        }

        var definition = State.Subscriptions.FirstOrDefault(_ => _.Identifier == subscriptionId);
        if (definition is null)
        {
            await RemoveReminder(reminderName);
            return;
        }

        try
        {
            var namespaces = await GrainFactory.GetGrain<INamespaces>(_targetEventStoreName).GetAll();
            await RetryPendingRevocations(definition);
            namespaces = await CanonicalNamespaces(definition, namespaces);

            // What the subscription should hold is the same in every namespace, so it is compared once. Only a namespace
            // that is not known to be subscribed, or all of them when the definition changed, costs a call to an observer.
            var hasCurrentEventTypes = await HasCurrentEventTypesWithoutFailing(definition);
            var healthCheckResults = await Task.WhenAll(namespaces.Select(async ns => (Namespace: ns, Healthy: hasCurrentEventTypes && await IsKnownToBeSubscribed(definition, ns))));
            var unhealthy = healthCheckResults.Where(result => !result.Healthy).Select(result => result.Namespace).ToArray();

            if (unhealthy.Length > 0)
            {
                logger.SubscriptionHealthCheckFailed(definition.Identifier);
                await RefreshSubscription(definition, unhealthy);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorProcessingSubscriptionReminder(ex, definition.Identifier);
        }
        finally
        {
            // Re-schedule the reminder for the next check, a whole period away
            await ScheduleSubscriptionReminder(definition.Identifier, _subscriptionReminderPeriod);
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

    /// <summary>
    /// Waits before the next poll, saying whether there is still time to poll again.
    /// </summary>
    /// <param name="deadline">When the caller's timeout runs out.</param>
    /// <returns>True when the caller waited and should look again, false when the deadline has passed.</returns>
    /// <remarks>
    /// The deadline is tested here, after a look has already happened, rather than before one. Testing it first
    /// means an exhausted budget produces a timeout describing state nobody examined - and worse, that the
    /// registration poll spending the budget skips the readiness check entirely, which is the check that would
    /// have said the subscription was ready all along.
    /// </remarks>
    static async Task<bool> WaitToRetry(DateTime deadline)
    {
        if (DateTime.UtcNow >= deadline)
        {
            return false;
        }

        await Task.Delay(_pollInterval);
        return true;
    }

    EventStoreSubscriptionDefinition WidenAgainstCommitted(EventStoreSubscriptionDefinition definition)
    {
        var existing = _reservations.TryGetValue(definition.Identifier, out var pending)
            ? pending.Fallback
            : State.Subscriptions.FirstOrDefault(s => s.Identifier == definition.Identifier);
        var omitted = EventStoreSubscriptionDefinitionWidening.Omitted(existing, definition);
        if (omitted.Length > 0)
        {
            logger.RetainingEventTypesOmittedByRegistration(definition.Identifier, string.Join(", ", omitted.Select(eventType => eventType.ToString())));
        }

        return EventStoreSubscriptionDefinitionWidening.Widen(existing, definition);
    }

    async Task Apply(EventStoreSubscriptionDefinition definition)
    {
        var subscriptions = State.Subscriptions.ToList();
        subscriptions.RemoveAll(s => s.Identifier == definition.Identifier);
        subscriptions.Add(definition);
        State.Subscriptions = subscriptions;
        await WriteStateAsync();

        await ScheduleSubscriptionReminder(definition.Identifier);

        // The state is written first, so a concurrent reminder already filters by the new restriction.
        // Sweep even on the first Add to revoke legacy observers; reminders retry only failed revocations.
        var targetNamespaces = await GrainFactory.GetGrain<INamespaces>(_targetEventStoreName).GetAll();
        await RevokeUnobserved(definition, targetNamespaces);
    }

    async Task RemoveDefinition(EventStoreSubscriptionId subscriptionId)
    {
        var definition = State.Subscriptions.FirstOrDefault(s => s.Identifier == subscriptionId);
        if (definition is null)
        {
            return;
        }

        var subscriptions = State.Subscriptions.ToList();
        subscriptions.RemoveAll(s => s.Identifier == subscriptionId);
        State.Subscriptions = subscriptions;
        await WriteStateAsync();

        await RemoveReminder(GetSubscriptionReminderName(subscriptionId));

        var namespaces = await GrainFactory.GetGrain<INamespaces>(_targetEventStoreName).GetAll();
        await Unsubscribe(namespaces, definition);
        await RevokeUnobserved(definition, namespaces);
        _pendingRevocations.Remove(subscriptionId);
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

            return await ObserverFor(definition, namespaceName).IsSubscribed();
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

    async Task EnsureSubscriptionOnActivation(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        await ScheduleSubscriptionReminder(definition.Identifier);
        await RevokeUnobserved(definition, namespaces);
        await RefreshSubscription(definition, namespaces);
    }

    /// <summary>
    /// Ensures a subscription on activation without letting a failure fail the activation.
    /// </summary>
    /// <param name="definition">The <see cref="EventStoreSubscriptionDefinition"/> to ensure.</param>
    /// <param name="namespaces">The namespaces of the target event store.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// One subscription that cannot be refreshed - a namespace whose database name differs only by case from an
    /// existing one is such a case - must not fail the activation of this grain, because that fails the startup of the
    /// whole kernel for every other event store. The reminder scheduled first re-checks and refreshes it, quickly the first time and then every safety-net period.
    /// </remarks>
    async Task EnsureSubscriptionOnActivationWithoutFailing(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        try
        {
            await EnsureSubscriptionOnActivation(definition, namespaces);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ActivationRefreshFailed(ex, definition.Identifier);
        }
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
            var subscribed = await observer.IsSubscribed();
            if (subscribed)
            {
                if (await IsSubscribedToCurrentEventTypes(observer, definition))
                {
                    // Already subscribed with the current event types - no need to unsubscribe and re-subscribe
                    // This eliminates the event loss gap that occurs every 60 seconds
                    logger.SubscriptionAlreadyActive(definition.Identifier, namespaceName);
                    return;
                }

                // Subscribed, but the definition's event types have changed since - re-subscribing overwrites
                // the observer's event type list in place, so there is no unsubscribe/gap in between.
                logger.SubscriptionEventTypesChanged(definition.Identifier, namespaceName);
            }

            // Not subscribed yet, or subscribed with a stale event type list - (re)subscribe now
            logger.Subscribing(definition.Identifier, namespaceName);
            await Subscribe(observer, definition);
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

    async Task<bool> IsSubscribedToCurrentEventTypes(IObserver observer, EventStoreSubscriptionDefinition definition)
    {
        var observerDefinition = await GetObserverDefinition(definition);
        var currentMode = observerDefinition.GenerationDelivery;
        if (currentMode != definition.GenerationDelivery)
        {
            return false;
        }

        var eventTypes = await observer.GetEventTypes();
        return definition.GenerationDelivery == EventGenerationDelivery.Pinned
            ? eventTypes.ToHashSet().SetEquals(definition.EventTypes)
            : eventTypes.Select(eventType => eventType.Id).ToHashSet().SetEquals(definition.EventTypes.Select(eventType => eventType.Id));
    }

    async Task<bool> CheckSubscriptionForNamespace(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        try
        {
            var observer = await GetObserver(definition, namespaceName);
            if (!await observer.IsSubscribed())
            {
                return false;
            }

            var current = await GetObserverDefinition(definition);
            return current.GenerationDelivery == definition.GenerationDelivery &&
                (definition.GenerationDelivery == EventGenerationDelivery.Compatibility || await IsSubscribedToCurrentEventTypes(observer, definition));
        }
        catch (Exception ex)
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

    async Task Unsubscribe(IEnumerable<EventStoreNamespaceName> namespaces, EventStoreSubscriptionDefinition definition)
    {
        logger.Unregistering(definition.Identifier);

        var canonical = await CanonicalNamespaces(definition, namespaces);
        var tasks = canonical.Select(namespaceName => UnsubscribeIfSubscribed(definition, namespaceName));
        await Task.WhenAll(tasks);
    }

    async Task UnsubscribeIfSubscribed(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        await UnsubscribeIfSubscribed(definition, await GetObserver(definition, namespaceName), namespaceName);
    }

    async Task UnsubscribeIfSubscribed(EventStoreSubscriptionDefinition definition, IObserver observer, EventStoreNamespaceName namespaceName)
    {
        var subscribed = await observer.IsSubscribed();

        if (subscribed)
        {
            logger.Unsubscribing(definition.Identifier, namespaceName);
            await observer.Unsubscribe();
            return;
        }

        logger.AlreadyUnsubscribed(definition.Identifier, namespaceName);
    }

    async Task<IEnumerable<EventStoreNamespaceName>> CanonicalNamespaces(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var canonical = await Task.WhenAll(namespaces.Select(name => GetSourceNamespace(definition, name)));
        return canonical.Where(_ => _ is not null).Select(_ => _!).Distinct().ToArray();
    }

    /// <summary>
    /// Gets the name the source event store knows a target namespace by, when the subscription observes it and the source has it.
    /// </summary>
    /// <param name="definition">The <see cref="EventStoreSubscriptionDefinition"/>.</param>
    /// <param name="namespaceName">The namespace of the target event store.</param>
    /// <returns>The source namespace, or null when it is not observed or the source event store does not have it.</returns>
    /// <remarks>
    /// A subscription never creates a namespace in its source event store: an observer there activates its event sequence,
    /// and activating that creates the namespace. Only a namespace that exists is ever given an observer.
    /// </remarks>
    async Task<EventStoreNamespaceName?> GetSourceNamespace(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName)
    {
        if (!SubscriptionObservation.Observes(namespaceName))
        {
            return null;
        }

        return await GrainFactory.GetGrain<INamespaces>(definition.SourceEventStore).GetCanonical(namespaceName);
    }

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
        HashSet<EventStoreNamespaceName> failed = [];
        foreach (var name in namespaces.Where(name => !SubscriptionObservation.Observes(name)))
        {
            if (!await TryRevoke(definition, name))
            {
                failed.Add(name);
            }
        }

        _pendingRevocations.Remove(definition.Identifier);
        if (failed.Count > 0)
        {
            _pendingRevocations[definition.Identifier] = failed;
        }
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
            var sourceNamespaces = GrainFactory.GetGrain<INamespaces>(definition.SourceEventStore);
            var canonical = await sourceNamespaces.GetCanonical(namespaceName);
            if (canonical is not null)
            {
                await UnsubscribeIfSubscribed(definition, ObserverFor(definition, canonical), canonical);
            }

            return true;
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
        var sourceNamespace = await GetSourceNamespace(definition, namespaceName)
            ?? throw new InvalidOperationException($"Subscription '{definition.Identifier}' cannot observe namespace '{namespaceName}': it is not observed or the source event store '{definition.SourceEventStore}' does not have it.");

        return ObserverFor(definition, sourceNamespace);
    }

    IObserver ObserverFor(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName namespaceName) =>
        GrainFactory.GetGrain<IObserver>(new ObserverKey(ObserverIdFor(definition), definition.SourceEventStore, namespaceName, EventSequenceId.Outbox));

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
