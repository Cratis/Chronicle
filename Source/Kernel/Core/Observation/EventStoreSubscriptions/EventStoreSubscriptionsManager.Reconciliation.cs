// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <content>
/// Reconciles published subscriptions from committed lifecycle events.
/// </content>
public partial class EventStoreSubscriptionsManager
{
    readonly HashSet<EventStoreSubscriptionId> _refreshPending = [];
    readonly HashSet<EventStoreSubscriptionId> _deliveredRefreshDue = [];
    readonly HashSet<EventStoreSubscriptionId> _discoveredRows = [];
    readonly Dictionary<EventStoreSubscriptionId, HashSet<EventStoreName>> _formerSourcesPending = [];
    readonly Dictionary<EventStoreSubscriptionId, EventStoreName> _missingSources = [];

    static EventStoreSubscriptionHistory.Committed AsPublished(EventStoreSubscriptionDefinition? definition)
    {
        EventStoreSubscriptionLifecycle lifecycle = definition is null
            ? new EventStoreSubscriptionLifecycle.NotLive([])
            : new EventStoreSubscriptionLifecycle.Live(definition, EventSequenceNumber.BeforeFirst, []);
        return new(EventSequenceNumber.BeforeFirst, lifecycle);
    }

    static string GetCleanupReminderName(EventStoreSubscriptionId id, EventStoreName source) =>
        $"{CleanupReminderPrefix}{KeyHelper.Combine(id, source)}";

    static (EventStoreSubscriptionId Id, EventStoreName Source)? TryParseCleanupReminder(string reminderName)
    {
        if (!reminderName.StartsWith(CleanupReminderPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        // Subscription registration rejects the key separator in store names, so the final separator delimits the source.
        var key = reminderName.AsSpan(CleanupReminderPrefix.Length);
        var separator = key.LastIndexOf(KeyHelper.Separator);
        return separator <= 0 || separator == key.Length - 1
            ? null
            : (new EventStoreSubscriptionId(key[..separator].ToString()), new EventStoreName(key[(separator + 1)..].ToString()));
    }

    async Task FollowReleaseFloor(bool discoveryReminder = false)
    {
        var reached = EventStoreSubscriptionsFloor.IsReached(Releases);
        if (reached == _historyApplies)
        {
            return;
        }

        _historyApplies = reached;
        if (!reached)
        {
            logger.UsingPublishedSubscriptions(_targetEventStoreName);
            return;
        }

        logger.UsingCommittedSubscriptions(_targetEventStoreName);
        if (!discoveryReminder)
        {
            await DiscoverAndReconcile();
        }
    }

    /// <summary>
    /// Reconciles every subscription the target knows of, from its rows and, when enabled, committed history. It keeps the periodic
    /// discovery reminder registered whether or not discovery succeeded. The reminder is the safety net that converges a
    /// committed registration nothing triggered, such as one whose source event store appeared later.
    /// </summary>
    /// <param name="fromReminder">Whether the discovery reminder itself triggered this pass, so it is already registered.</param>
    async Task DiscoverAndReconcile(bool fromReminder = false)
    {
        try
        {
            var rows = await TargetStorage.EventStoreSubscriptions.GetAll();
            var ids = rows.Select(definition => definition.Identifier);
            _discoveredRows.UnionWith(ids);
            if (_historyApplies)
            {
                ids = ids.Concat(await History.Discover());
            }

            await NamespaceSubscriptionSetup.Run(ids.Distinct().ToArray(), ServiceProvider.GetService<ISubscriptionAdmission>(), ReconcileDiscovered);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.DiscoveryFailed(ex, _targetEventStoreName);
        }
        finally
        {
            _discoveredRows.Clear();
        }

        if (fromReminder)
        {
            return;
        }

        try
        {
            await this.RegisterOrUpdateReminder(DiscoveryReminder, _subscriptionReminderPeriod, _subscriptionReminderPeriod);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.DiscoveryReminderNotRegistered(ex, _targetEventStoreName);
        }
    }

    async Task ReconcileDiscovered(EventStoreSubscriptionId id)
    {
        try
        {
            await Reconcile(id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ActivationRefreshFailed(ex, id);
        }
    }

    async Task<bool> TryReconcile(EventStoreSubscriptionId id, bool forLegacyWait = false)
    {
        var historyForLegacyWait = false;
        try
        {
            historyForLegacyWait = forLegacyWait && await LegacyWaitNeedsHistory(id);
            await Reconcile(id, historyForLegacyWait: historyForLegacyWait);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException && (historyForLegacyWait || ex is not EventStoreSubscriptionRetryNotScheduled))
        {
            // The legacy wait polls even without a reminder. Other triggers need a reminder if they don't retry themselves.
            logger.SubscriptionReconcileFailed(ex, id);
            return false;
        }
    }

    async Task Reconcile(EventStoreSubscriptionId id, bool healthCheck = false, EventStoreSubscriptionHistory.Committed? delivered = null, bool historyForLegacyWait = false)
    {
        _deliveredRefreshDue.Remove(id);
        try
        {
            healthCheck &= !_refreshPending.Contains(id);
            if (_historyApplies || historyForLegacyWait)
            {
                await ReconcileCommitted(id, healthCheck);
            }
            else
            {
                var desired = delivered ?? AsPublished(await TargetStorage.EventStoreSubscriptions.Get(id));
                var formerSources = FormerSourcesFor(id);
                var changed = await Publish(id, desired, formerSources, healthCheck);
                await ReconcileObservers(id, desired, formerSources, healthCheck && changed == false);
            }

            _refreshPending.Remove(id);
            _formerSourcesPending.Remove(id);
        }
        catch (Exception reconcileFailure)
        {
            _refreshPending.Add(id);
            try
            {
                await ScheduleSubscriptionReminder(id, _subscriptionReminderPeriod);
            }
            catch (Exception scheduleFailure)
            {
                // Without a scheduled retry the failure must reach the caller, so the reactor or client retries instead.
                throw new EventStoreSubscriptionRetryNotScheduled(id, reconcileFailure, scheduleFailure);
            }

            throw;
        }
    }

    /// <summary>
    /// Publishes a registration delivered below the release floor and leaves its observers to the subscription reminder.
    /// </summary>
    /// <param name="definition">The delivered subscription definition.</param>
    /// <remarks>
    /// Silos running 19.262.0 or earlier call <see cref="Add"/> before they append. If a failing or slow observer made
    /// that call fail, the row would be live without a commit, and reaching the floor would then remove it.
    /// </remarks>
    async Task PublishDelivered(EventStoreSubscriptionDefinition definition)
    {
        var id = definition.Identifier;

        // Publishing schedules the reminder. The pending refresh makes its next tick reconcile every observer.
        _refreshPending.Add(id);

        // Registrations arriving faster than its delay must not keep pushing that tick back, so an already due one is kept.
        await Publish(id, AsPublished(definition), FormerSourcesFor(id), healthCheck: false, scheduleRefresh: !_deliveredRefreshDue.Contains(id));
        _deliveredRefreshDue.Add(id);
    }

    async Task ReconcileCommitted(EventStoreSubscriptionId id, bool healthCheck)
    {
        var history = History;
        var formerSources = FormerSourcesFor(id);
        while (true)
        {
            List<EventStoreSubscriptionDefinition> registered = [];
            var committed = await history.Read(id, (_, lifecycle) =>
            {
                if (lifecycle is EventStoreSubscriptionLifecycle.Live live)
                {
                    registered.Add(live.Definition);
                }
            });

            // A commit since the read can make the row live again, and deleting it would make forwarding subscribers read the
            // registration from the history until the row is back.
            // Checking right before the deletion narrows that gap; it does not close it.
            async Task<bool> CanDelete() => await history.TailOf(id) == committed.Tail;

            var changed = await Publish(id, committed, formerSources, healthCheck, canDelete: CanDelete, registered: registered);
            if (changed is null || await history.TailOf(id) != committed.Tail)
            {
                // An append while publishing the row must be folded before touching an observer.
                healthCheck = false;
                continue;
            }

            await ReconcileObservers(id, committed, formerSources, healthCheck && changed == false);
            return;
        }
    }

    HashSet<EventStoreName> FormerSourcesFor(EventStoreSubscriptionId id)
    {
        if (!_formerSourcesPending.TryGetValue(id, out var sources))
        {
            sources = [];
            _formerSourcesPending.Add(id, sources);
        }

        return sources;
    }

    /// <summary>
    /// Makes the row of a subscription match the given registration.
    /// </summary>
    /// <param name="id">The subscription identifier.</param>
    /// <param name="committed">The registration to publish.</param>
    /// <param name="formerSources">The sources to clean up, extended with the ones found here.</param>
    /// <param name="healthCheck">Whether a periodic health check triggered this.</param>
    /// <param name="scheduleRefresh">Whether to schedule the subscription reminder.</param>
    /// <param name="canDelete">Optional check made immediately before the row is deleted.</param>
    /// <param name="registered">Every definition committed history has held, when publishing from history.</param>
    /// <returns>Whether the row changed; null when <paramref name="canDelete"/> refused the deletion and nothing was published.</returns>
    async Task<bool?> Publish(
        EventStoreSubscriptionId id,
        EventStoreSubscriptionHistory.Committed committed,
        HashSet<EventStoreName> formerSources,
        bool healthCheck,
        bool scheduleRefresh = true,
        Func<Task<bool>>? canDelete = null,
        IReadOnlyCollection<EventStoreSubscriptionDefinition>? registered = null)
    {
        var definitions = TargetStorage.EventStoreSubscriptions;
        var row = await definitions.Get(id);
        var definition = committed.Definition;
        var formerSource = row?.SourceEventStore != definition?.SourceEventStore ? row?.SourceEventStore : null;
        if (formerSource is not null)
        {
            formerSources.Add(formerSource);
        }

        formerSources.UnionWith(committed.Lifecycle.HistoricSources);
        if (scheduleRefresh && (definition is not null || formerSources.Count > 0))
        {
            await ScheduleSubscriptionReminder(id, healthCheck ? _subscriptionReminderPeriod : _subscriptionReminderDelay);
        }

        if (formerSource is not null && !committed.Lifecycle.HistoricSources.Contains(formerSource))
        {
            // Remember a source the log cannot recover before deleting or replacing its row. Cleanup still runs after publication.
            await this.RegisterOrUpdateReminder(GetCleanupReminderName(id, formerSource), _subscriptionReminderPeriod, _subscriptionReminderPeriod);
        }

        var changed = !EventStoreSubscriptionCoverage.Matches(row, definition);
        if (changed && definition is null)
        {
            if (canDelete is not null && !await canDelete())
            {
                return null;
            }

            await definitions.Delete(id);
        }
        else if (changed)
        {
            await definitions.Save(definition!);
            if (row is not null && registered?.Any(earlier => EventStoreSubscriptionCoverage.IsSamePolicy(row, earlier)) == false)
            {
                logger.RevertedUncommittedSubscriptionChange(id, _targetEventStoreName);
            }
        }

        // Discovery can find a row whose registration was never committed, because the silo stopped between publishing and appending.
        if (definition is null && _discoveredRows.Remove(id))
        {
            logger.RemovedSubscriptionWithoutRegistration(id);
        }

        var others = State.Subscriptions.Where(current => current.Identifier != id);
        State.Subscriptions = definition is null ? others.ToArray() : [.. others, definition];
        return changed;
    }

    async Task ReconcileObservers(EventStoreSubscriptionId id, EventStoreSubscriptionHistory.Committed result, HashSet<EventStoreName> formerSources, bool healthCheck)
    {
        var committed = result.Definition;
        if (committed is null && formerSources.Count == 0)
        {
            await RemoveReminder(GetSubscriptionReminderName(id));
            return;
        }

        var namespaces = await Observers.TargetNamespaces();
        foreach (var source in formerSources.Where(source => source != committed?.SourceEventStore))
        {
            if (!await CleanupFormerSource(id, source, namespaces))
            {
                throw new InvalidOperationException($"Could not revoke every namespace of subscription '{id}'.");
            }

            if (!result.Lifecycle.HistoricSources.Contains(source))
            {
                await RemoveReminder(GetCleanupReminderName(id, source));
            }
        }

        if (committed is null)
        {
            _pendingRevocations.Remove(id);
            _missingSources.Remove(id);
            await RemoveReminder(GetSubscriptionReminderName(id));
        }
        else if (!await Observers.SourceIsRegistered(committed))
        {
            // There is nothing to attach to or revoke yet, and asking for the namespaces of the source would create it.
            // The subscription attaches when the source is added.
            _pendingRevocations.Remove(id);
            WarnOfMissingSource(committed);
        }
        else if (healthCheck)
        {
            _missingSources.Remove(id);
            await RetryPendingRevocations(committed);
            await CheckHealthAndRefresh(committed, namespaces);
        }
        else
        {
            _missingSources.Remove(id);
            await RevokeUnobserved(committed, namespaces);
            await RefreshSubscription(committed, namespaces);
        }
    }

    void WarnOfMissingSource(EventStoreSubscriptionDefinition definition)
    {
        // Reconciliation repeats for as long as the source is missing. Only a change is worth another warning.
        if (_missingSources.TryGetValue(definition.Identifier, out var warnedOf) && warnedOf == definition.SourceEventStore) return;

        _missingSources[definition.Identifier] = definition.SourceEventStore;
        logger.SourceEventStoreMissing(definition.Identifier, _targetEventStoreName, definition.SourceEventStore);
    }

    async Task<bool> CleanupFormerSource(EventStoreSubscriptionId id, EventStoreName source, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var former = new EventStoreSubscriptionDefinition(id, source, []);

        // A source that does not exist has no observer to stop, and asking for its namespaces would create it.
        if (!await Observers.SourceIsRegistered(former)) return true;

        var unsubscribed = await Unsubscribe(namespaces, former);
        var failedRevocations = await FindFailedRevocations(former, namespaces);
        return unsubscribed && failedRevocations.Count == 0;
    }

    async Task RetryCleanup(string reminderName, EventStoreSubscriptionId id, EventStoreName source)
    {
        try
        {
            var row = await TargetStorage.EventStoreSubscriptions.Get(id);
            var liveForSource = row?.SourceEventStore == source;
            if (_historyApplies)
            {
                var history = History;
                var committed = await history.Read(id);
                if (await history.TailOf(id) != committed.Tail)
                {
                    return;
                }

                liveForSource = committed.Definition?.SourceEventStore == source;
                if (!liveForSource && row?.SourceEventStore == source)
                {
                    // The subscription reminder will retry publication before cleanup.
                    return;
                }
            }

            if (liveForSource || await CleanupFormerSource(id, source, await Observers.TargetNamespaces()))
            {
                await RemoveReminder(reminderName);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.ErrorProcessingSubscriptionReminder(ex, id);
        }
    }

    async Task CheckHealthAndRefresh(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var canonical = await CanonicalNamespaces(definition, namespaces);
        var hasCurrentEventTypes = await HasCurrentEventTypesWithoutFailing(definition);
        var results = await Task.WhenAll(canonical.Select(async ns => (Namespace: ns, Healthy: hasCurrentEventTypes && await IsKnownToBeSubscribed(definition, ns))));
        var unhealthy = results.Where(result => !result.Healthy).Select(result => result.Namespace).ToArray();
        if (unhealthy.Length > 0)
        {
            logger.SubscriptionHealthCheckFailed(definition.Identifier);
            await RefreshSubscription(definition, unhealthy);
        }
    }
}
