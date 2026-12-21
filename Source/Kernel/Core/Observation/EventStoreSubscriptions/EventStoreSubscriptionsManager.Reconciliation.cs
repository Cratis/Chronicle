// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <content>
/// Reconciles published subscriptions from committed lifecycle events.
/// </content>
public partial class EventStoreSubscriptionsManager
{
    readonly HashSet<EventStoreSubscriptionId> _refreshPending = [];
    readonly Dictionary<EventStoreSubscriptionId, HashSet<EventStoreName>> _formerSourcesPending = [];

    /// <summary>
    /// Reconciles every subscription the target knows of, from its rows and its committed history, and keeps the periodic
    /// discovery reminder registered whether or not discovery succeeded. The reminder is the safety net that converges a
    /// committed registration nothing triggered, such as one whose source event store appeared later.
    /// </summary>
    /// <param name="fromReminder">Whether the discovery reminder itself triggered this pass, so it is already registered.</param>
    async Task DiscoverAndReconcile(bool fromReminder = false)
    {
        try
        {
            var rows = await TargetStorage.EventStoreSubscriptions.GetAll();
            foreach (var id in rows.Select(definition => definition.Identifier).Concat(await History.Discover()).Distinct())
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
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.DiscoveryFailed(ex, _targetEventStoreName);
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

    async Task<bool> TryReconcile(EventStoreSubscriptionId id)
    {
        try
        {
            await Reconcile(id);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not EventStoreSubscriptionRetryNotScheduled)
        {
            // A trigger is only a hint. The reminder retries without failing the caller or reactor partition.
            logger.SubscriptionReconcileFailed(ex, id);
            return false;
        }
    }

    async Task Reconcile(EventStoreSubscriptionId id, bool healthCheck = false)
    {
        try
        {
            await ReconcileCommitted(id, healthCheck && !_refreshPending.Contains(id));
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

    async Task ReconcileCommitted(EventStoreSubscriptionId id, bool healthCheck)
    {
        var history = History;
        var formerSources = FormerSourcesFor(id);
        while (true)
        {
            var committed = await history.Read(id);
            var changed = await Publish(id, committed, formerSources, healthCheck);
            if (await history.TailOf(id) != committed.Tail)
            {
                // An append while saving the row must be folded before touching an observer.
                healthCheck = false;
                continue;
            }

            await ReconcileObservers(id, committed, formerSources, healthCheck && !changed);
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

    async Task<bool> Publish(EventStoreSubscriptionId id, EventStoreSubscriptionHistory.Committed committed, HashSet<EventStoreName> formerSources, bool healthCheck)
    {
        var definitions = TargetStorage.EventStoreSubscriptions;
        var row = await definitions.Get(id);
        var definition = committed.Definition;
        if (row is not null && row.SourceEventStore != definition?.SourceEventStore)
        {
            formerSources.Add(row.SourceEventStore);
        }

        formerSources.UnionWith(committed.Lifecycle.HistoricSources);
        if (definition is not null || formerSources.Count > 0)
        {
            await ScheduleSubscriptionReminder(id, healthCheck ? _subscriptionReminderPeriod : _subscriptionReminderDelay);
        }

        var changed = !EventStoreSubscriptionCoverage.Matches(row, definition);
        if (changed)
        {
            await (definition is null ? definitions.Delete(id) : definitions.Save(definition));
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
            var former = new EventStoreSubscriptionDefinition(id, source, []);
            await Unsubscribe(namespaces, former);
            await RevokeUnobserved(former, namespaces);
            if (_pendingRevocations.ContainsKey(id))
            {
                throw new InvalidOperationException($"Could not revoke every namespace of subscription '{id}'.");
            }
        }

        if (committed is null)
        {
            await RemoveReminder(GetSubscriptionReminderName(id));
        }
        else if (healthCheck)
        {
            await RetryPendingRevocations(committed);
            await CheckHealthAndRefresh(committed, namespaces);
        }
        else
        {
            await RevokeUnobserved(committed, namespaces);
            await RefreshSubscription(committed, namespaces);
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
