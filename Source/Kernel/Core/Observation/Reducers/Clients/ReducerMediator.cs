// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

/// <summary>
/// Represents an implementation of <see cref="IReducerMediator"/>.
/// </summary>
[Singleton]
public class ReducerMediator : IReducerMediator
{
    readonly ConcurrentDictionary<ReducerMediatorKey, ReducerEventsObserver> _observers = new();
    readonly ConcurrentDictionary<ReducerMediatorKey, ReducerReplayObserver> _replayObservers = new();
    readonly ConcurrentDictionary<ReducerMediatorKey, ReducerPageObserver> _pageObservers = new();
    readonly ConcurrentDictionary<ReducerMediatorKey, PageDeliveryDefinition> _pageDeliveries = new();

    /// <inheritdoc/>
    public void Subscribe(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReducerEventsObserver target)
    {
        var key = new ReducerMediatorKey(reducerId, connectionId, eventStore, @namespace);
        _observers[key] = target;

        // A stream that replaces an earlier one starts without that stream's page delegate; it subscribes to pages itself if it wants them.
        _pageObservers.TryRemove(key, out _);
        _pageDeliveries.TryRemove(key, out _);
    }

    /// <inheritdoc/>
    public bool HasSubscription(ReducerId reducerId, ConnectionId connectionId, EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        _observers.ContainsKey(new ReducerMediatorKey(reducerId, connectionId, eventStore, @namespace));

    /// <inheritdoc/>
    public void SubscribePages(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReducerPageObserver target,
        PageDeliveryDefinition? pageDelivery = null)
    {
        var key = new ReducerMediatorKey(reducerId, connectionId, eventStore, @namespace);
        _pageDeliveries[key] = pageDelivery ?? new();
        _pageObservers[key] = target;
    }

    /// <inheritdoc/>
    public PageDeliveryDefinition? GetPageDelivery(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace)
    {
        var key = new ReducerMediatorKey(reducerId, connectionId, eventStore, @namespace);
        return _pageObservers.ContainsKey(key) && _pageDeliveries.TryGetValue(key, out var pageDelivery) ? pageDelivery : null;
    }

    /// <inheritdoc/>
    public void OnNextPage(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IReadOnlyList<ReduceOperation> operations,
        IReadOnlyDictionary<Key, TaskCompletionSource<ReducerSubscriberResult>> completions)
    {
        if (_pageObservers.TryGetValue(new(reducerId, connectionId, eventStore, @namespace), out var pageObserver))
        {
            pageObserver(operations, completions);
            return;
        }

        // The client did not declare pages, so it reduces one partition at a time.
        foreach (var operation in operations)
        {
            OnNext(reducerId, connectionId, eventStore, @namespace, operation, completions[operation.Partition]);
        }
    }

    /// <inheritdoc/>
    public void SubscribeReplayNotifications(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReducerReplayObserver target)
    {
        _replayObservers[new(reducerId, connectionId, eventStore, @namespace)] = target;
    }

    /// <inheritdoc/>
    public void OnNext(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReduceOperation operation,
        TaskCompletionSource<ReducerSubscriberResult> taskCompletionSource)
    {
        if (_observers.TryGetValue(new(reducerId, connectionId, eventStore, @namespace), out var observable))
        {
            observable(operation, taskCompletionSource);
        }
        else
        {
            taskCompletionSource.SetResult(new(ObserverSubscriberResult.Disconnected(), new ExpandoObject()));
        }
    }

    /// <inheritdoc/>
    public void OnBeginReplay(ReducerId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        NotifyReplayObservers(reducerId, eventStore, @namespace, ReplayState.BeginReplay, string.Empty);

    /// <inheritdoc/>
    public void OnEndReplay(ReducerId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        NotifyReplayObservers(reducerId, eventStore, @namespace, ReplayState.EndReplay, string.Empty);

    /// <inheritdoc/>
    public void OnBeginReplayPartition(ReducerId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, Key partition) =>
        NotifyReplayObservers(reducerId, eventStore, @namespace, ReplayState.BeginReplayPartition, partition.Value.ToString()!);

    /// <inheritdoc/>
    public void OnEndReplayPartition(ReducerId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, Key partition) =>
        NotifyReplayObservers(reducerId, eventStore, @namespace, ReplayState.EndReplayPartition, partition.Value.ToString()!);

    /// <inheritdoc/>
    public bool Disconnected(
        ReducerId reducerId,
        ConnectionId connectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReducerEventsObserver target,
        ReducerReplayObserver replayTarget)
    {
        var key = new ReducerMediatorKey(reducerId, connectionId, eventStore, @namespace);
        var ownsEvents = RemoveIfOwned(_observers, key, target);
        if (ownsEvents)
        {
            _pageObservers.TryRemove(key, out _);
            _pageDeliveries.TryRemove(key, out _);
        }

        RemoveIfOwned(_replayObservers, key, replayTarget);
        return ownsEvents;
    }

    static bool RemoveIfOwned<TObserver>(ConcurrentDictionary<ReducerMediatorKey, TObserver> observers, ReducerMediatorKey key, TObserver target)
        where TObserver : Delegate
    {
        if (!observers.TryGetValue(key, out var current))
        {
            return true;
        }

        return ReferenceEquals(current, target) && (observers.TryRemove(new KeyValuePair<ReducerMediatorKey, TObserver>(key, current)) || !observers.ContainsKey(key));
    }

    void NotifyReplayObservers(ReducerId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, ReplayState replayState, string partition)
    {
        foreach (var (key, observer) in _replayObservers)
        {
            if (key.ReducerId == reducerId && key.EventStore == eventStore && key.Namespace == @namespace)
            {
                observer(replayState, partition);
            }
        }
    }
}
