// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Projections;

public partial class ProjectionsManager
{
    const int NamespaceRepairConcurrency = 2;

    /// <summary>
    /// Matches automatic subscribe admission without sharing its permits or honoring its configured override.
    /// </summary>
    static readonly int _projectionSubscriptionConcurrency = SubscriptionAdmission.ResolveLimit(0, Environment.ProcessorCount);

    readonly Dictionary<EventStoreNamespaceName, (DateTimeOffset Started, TimeSpan Cooldown)> _subscriptionRepairAttempts = [];

    /// <inheritdoc/>
    public Task EnsureSubscribedIn(EventStoreNamespaceName @namespace) => SubscribeInNamespace(@namespace);

    /// <inheritdoc/>
    public Task RepairSubscribedIn(EventStoreNamespaceName @namespace, TimeSpan cooldown)
    {
        if (cooldown <= TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        var now = _clock.GetUtcNow();
        foreach (var (previousNamespace, attempt) in _subscriptionRepairAttempts)
        {
            if (now - attempt.Started >= attempt.Cooldown)
            {
                _subscriptionRepairAttempts.Remove(previousNamespace);
            }
        }

        // Record admission before starting or joining the pass, so staggered requests from different shards share the cooldown.
        return _subscriptionRepairAttempts.TryAdd(@namespace, (now, cooldown)) ? SubscribeInNamespace(@namespace) : Task.CompletedTask;
    }

    /// <summary>
    /// Whether the observer has the event types of the definition a registration subscribed it with. An observer
    /// can be established with the subscription it made for the definition the registration replaced, and that one
    /// must not end what the registration owes. Compared by id, as the observer is subscribed with the generations
    /// the delivery of the definition asks for.
    /// </summary>
    /// <param name="observer">The observer that was subscribed.</param>
    /// <param name="definition">The definition it was subscribed for.</param>
    /// <param name="projection">The projection built from the definition.</param>
    /// <param name="owed">Whether the subscription is one a registration owes; any other is not asked about.</param>
    /// <returns>True when the observer has the event types, or the subscription is not one a registration owes.</returns>
    static async Task<bool> HasTheEventTypesOwed(IObserver observer, ProjectionDefinition definition, Engine.IProjection projection, bool owed)
    {
        if (!owed || definition.SubscribesToAllEvents) return true;

        // An observer that cannot say is not held back: only a subscription known to be another one is.
        var subscribed = await observer.GetEventTypes();
        return subscribed?.Ids.SetEquals(projection.EventTypes.Select(eventType => eventType.Id)) != false;
    }

    static Task RunSubscriptionWorkers<T>(IReadOnlyList<T> items, int concurrency, Func<T, Task> handle)
    {
        var next = -1;

        async Task Work()
        {
            int index;
            while ((index = Interlocked.Increment(ref next)) < items.Count)
            {
                await handle(items[index]);
            }
        }

        // Start workers on the activation scheduler, and let each take more work as soon as it finishes an item.
        return Task.WhenAll(Enumerable.Range(0, Math.Min(concurrency, items.Count)).Select(_ => Work()));
    }

    Task SubscribeInNamespace(EventStoreNamespaceName @namespace, bool reconcile = true)
    {
        // A fresh pass (namespace added, activation) subscribes even quarantined observers, which a reconciling
        // pass leaves alone. Joining a pending reconciling pass would lose that, so a fresh pass always runs.
        if (!reconcile)
        {
            return RunNamespaceSubscriptionPass(@namespace, reconcile);
        }

        if (_namespaceSubscriptions.TryGetValue(@namespace, out var pending))
        {
            return pending;
        }

        // Publish the promise before starting work: even synchronously completing dependencies must
        // not leave a completed pass in the map. Explicit callers join, rather than skip, pending work.
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _namespaceSubscriptions.Add(@namespace, completion.Task);
        _ = CompleteNamespaceSubscriptions(@namespace, reconcile, completion);
        return completion.Task;
    }

    async Task CompleteNamespaceSubscriptions(EventStoreNamespaceName @namespace, bool reconcile, TaskCompletionSource completion)
    {
        Exception? failure = null;
        do
        {
            _namespaceReruns.Remove(@namespace);
            try
            {
                await RunNamespaceSubscriptionPass(@namespace, reconcile);
            }
            catch (Exception exception)
            {
                failure ??= exception;
            }
        }
        while (_namespaceReruns.Contains(@namespace));

        // All joiners await requested reruns too. Remove the promise before completing it so a new
        // caller cannot join finished work. A failed pass still honors a retry requested while it ran.
        _namespaceSubscriptions.Remove(@namespace);
        if (failure is null) completion.TrySetResult();
        else completion.TrySetException(failure);
    }

    async Task RunNamespaceSubscriptionPass(EventStoreNamespaceName @namespace, bool reconcile)
    {
        var pass = SubscribeInNamespaceCore(@namespace, reconcile);
        _subscriptionPasses.Add(pass);
        try
        {
            await pass;
        }
        finally
        {
            _subscriptionPasses.Remove(pass);
        }
    }

    async Task SubscribeInNamespaceCore(EventStoreNamespaceName @namespace, bool reconcile)
    {
        var definitions = State.Projections.Where(IsCurrentActiveDefinition).ToArray();
        var missing = new ConcurrentBag<ProjectionDefinition>();
        await RunSubscriptionWorkers(definitions, _projectionSubscriptionConcurrency, async definition =>
        {
            try
            {
                var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(definition.Identifier, _eventStoreName, @namespace, definition.EventSequenceId));

                // An observer released while dormant is subscribed: its durable subscription and its queue entry hold the
                // subscription, and asking it would wake it. Starting, a silo leaving and the timers all pass here.
                var pair = (definition.Identifier, @namespace);
                var owed = _owedResubscribe.ContainsKey(pair);
                if (!owed && await IsHeldByDurableSubscription(definition, @namespace))
                {
                    _subscribed.TryAdd((definition.Identifier, @namespace), default);
                    return;
                }

                // What a registration still owes is not settled by an established subscription: an observer of a changed
                // definition has the one it made with the previous definition, without the event types added since.
                // Only pairs a registration left behind pay for it; everything else keeps the single cheap question.
                var revive = _pendingRevival.ContainsKey(pair);
                if (reconcile && !revive && !owed && await observer.IsSubscriptionEstablished())
                {
                    _subscribed.TryAdd((definition.Identifier, @namespace), default);
                    return;
                }

                _subscribed.TryRemove((definition.Identifier, @namespace), out _);
                var state = await observer.GetState();

                // A retired observer is left retired - unless a registration meant to revive it and ran out of
                // subscribe budget before it got there.
                if ((state.AlertDisposition == AlertDisposition.Retired && !revive) || (reconcile && state.RunningState == ObserverRunningState.Quarantined))
                {
                    _subscribed.TryAdd((definition.Identifier, @namespace), default);
                    return;
                }

                missing.Add(definition);
            }
            catch (Exception exception)
            {
                logger.FailedSettingDefinitionAndSubscribing(exception, definition.Identifier);
            }
        });

        // The projection engine needs no setup per namespace: it compiles a projection for a namespace the first time an
        // observer of that namespace asks for it, once per silo, and shares the compiled plan between namespaces.
        if (!missing.IsEmpty)
        {
            await SubscribeMissingInNamespace(@namespace, missing.ToArray(), reconcile);
        }
    }

    async Task<bool> IsHeldByDurableSubscription(ProjectionDefinition definition, EventStoreNamespaceName @namespace)
    {
        if (dormantObservers is null || _pendingRevival.ContainsKey((definition.Identifier, @namespace)))
        {
            return false;
        }

        try
        {
            // Dormant is the queue's word that the record and its entry are the subscription. A resident observer that lost its
            // live subscription with its silo has a record too, and is exactly what this manager repairs.
            return await dormantObservers.Find(new ObserverKey(definition.Identifier, _eventStoreName, @namespace, definition.EventSequenceId)) is
            {
                Kind: ObserverSubscriptionKind.Projection or ObserverSubscriptionKind.CollapsingProjection
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Without the answer the observer is asked, as it was before it could be released.
            return false;
        }
    }

    async Task SubscribeMissingInNamespace(EventStoreNamespaceName @namespace, IReadOnlyList<ProjectionDefinition> definitions, bool reconcile)
    {
        var readModels = (await GrainFactory.GetGrain<IReadModelsManager>(_eventStoreName).GetDefinitions())
            .ToDictionary(readModel => readModel.Identifier);
        await RunSubscriptionWorkers(definitions, _projectionSubscriptionConcurrency, async definition =>
        {
            try
            {
                if (!IsCurrentActiveDefinition(definition)) return;

                if (!readModels.TryGetValue(definition.ReadModel, out var readModel))
                {
                    throw new ReadModelNotFound(definition.ReadModel);
                }

                await SetProjectionDefinition(definition);

                // Reviving takes a fresh subscription: a reconciling one cannot end a retirement. Nothing else does: an
                // observer that may have the event types of a replaced definition gets the current ones by reconciling,
                // which leaves it retired or quarantined should it have become so since its state was read.
                var revive = _pendingRevival.ContainsKey((definition.Identifier, @namespace));
                await SubscribeIfNotSubscribed(definition, readModel, @namespace, reactivateRetired: revive, reconcile: reconcile && !revive);
                var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(definition.Identifier, _eventStoreName, @namespace, definition.EventSequenceId));
                if (!await observer.IsSubscriptionEstablished())
                {
                    if (!IsCurrentActiveDefinition(definition)) return;

                    var state = await observer.GetState();
                    if (state.AlertDisposition == AlertDisposition.Retired || state.RunningState == ObserverRunningState.Quarantined)
                    {
                        _subscribed.TryAdd((definition.Identifier, @namespace), default);
                        return;
                    }

                    logger.SubscriptionNotEstablished(definition.Identifier, @namespace);
                }
            }
            catch (Exception exception)
            {
                // An unhealthy artifact must not prevent healthy subscriptions or namespace creation.
                logger.FailedSettingDefinitionAndSubscribing(exception, definition.Identifier);
            }
        });
    }

    /// <summary>
    /// Repairs registration subscriptions using the activation-local cache. Only namespace-local
    /// triggers check real observer state, so idle tenants do not cause a whole-store observer sweep; the one exception is the
    /// slow check of the stored states (see <see cref="StoredStateCheckInterval"/>).
    /// </summary>
    /// <returns>A task representing the subscription repair.</returns>
    async Task ResubscribeProjectionsThatAreNotSubscribed()
    {
        if (_resubscribeRunning)
        {
            _resubscribeRequested = true;
            return;
        }

        _resubscribeRunning = true;
        try
        {
            do
            {
                _resubscribeRequested = false;
                await ResubscribeMissingProjections();
            }
            while (_resubscribeRequested);
        }
        finally
        {
            _resubscribeRunning = false;

            // Even a failed pass cannot consume a request that arrived while it was awaiting storage.
            if (_resubscribeRequested) ScheduleResubscribeProjectionsThatAreNotSubscribed();
        }
    }

    async Task ResubscribeMissingProjections()
    {
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        var activeDefinitions = State.Projections.Where(definition => definition.IsActive).ToArray();

        // After a silo departure the cache cannot be trusted: a pass that started before it can have re-added entries.
        var reconcileAll = _reconcileAllNamespaces;
        _reconcileAllNamespaces = false;

        await MarkDisconnectedProjectionsOwed(namespaces, activeDefinitions);

        // A pair a registration still owes is repaired even when it is cached: a pass that began before the
        // registration can have cached the subscription made with the definition it replaced.
        var owedNamespaces = _pendingRevival.Keys.Concat(_owedResubscribe.Keys).Select(pair => pair.Namespace).ToHashSet();

        // Select this pass's namespaces before repair starts changing the subscription cache.
        var missingNamespaces = namespaces.Where(namespaceName => reconcileAll || owedNamespaces.Contains(namespaceName) ||
            activeDefinitions.Any(definition => !_subscribed.ContainsKey((definition.Identifier, namespaceName)))).ToArray();
        await RunSubscriptionWorkers(missingNamespaces, NamespaceRepairConcurrency, async namespaceName =>
        {
            try
            {
                await EnsureSubscribedIn(namespaceName);
            }
            catch (Exception exception)
            {
                // The namespace pass logs individual failures; this scheduled repair has no caller to fail.
                logger.FailedEnsuringSubscriptionsInNamespace(exception, namespaceName);
            }
        });
    }

    bool IsCurrentActiveDefinition(ProjectionDefinition definition) =>
        !definition.UsesUnsupportedEventSequence() && !_removingProjections.Contains(definition.Identifier) && definition.IsActive && State.Projections.Contains(definition) && !IsBeingReplaced(definition);

    /// <summary>
    /// Whether the definition is the one to subscribe observers with: the one a registration in progress brings, or
    /// otherwise the registered one. Any other was replaced, and subscribing it would undo what replaced it.
    /// </summary>
    /// <param name="definition">The definition a subscription was started for.</param>
    /// <returns>True when observers are to be subscribed with it.</returns>
    bool IsTheDefinitionToSubscribe(ProjectionDefinition definition) =>
        (_registeringDefinitions.TryGetValue(definition.Identifier, out var registering) && registering == definition) ||
        IsCurrentActiveDefinition(definition);

    bool IsBeingReplaced(ProjectionDefinition definition)
    {
        var replaced = _registeringDefinitions.TryGetValue(definition.Identifier, out var registering) && registering != definition;
        if (replaced) _skippedWhileRegistering = true;
        return replaced;
    }

    async Task SetProjectionDefinition(ProjectionDefinition definition)
    {
        // Namespace passes may overlap. Share definition setup across them for this activation,
        // but remove failures so the next trigger retries the artifact.
        var setup = _projectionDefinitions.GetOrAdd(
            definition.Identifier,
            static (_, state) => new Lazy<Task>(() =>
                state.Manager.GrainFactory.GetGrain<IProjection>(new ProjectionKey(state.Definition.Identifier, state.Manager._eventStoreName)).SetDefinition(state.Definition)),
            (Manager: this, Definition: definition));
        try
        {
            await setup.Value;
        }
        catch
        {
            _projectionDefinitions.TryRemove(new KeyValuePair<ProjectionId, Lazy<Task>>(definition.Identifier, setup));
            throw;
        }
    }

    void ForgetSubscriptionsFor(ProjectionId identifier)
    {
        _projectionDefinitions.TryRemove(identifier, out _);
        foreach (var pair in _subscribed.Keys.Where(pair => pair.Projection == identifier))
        {
            _subscribed.TryRemove(pair, out _);
        }

        foreach (var pair in _pendingRevival.Keys.Where(pair => pair.Projection == identifier))
        {
            _pendingRevival.TryRemove(pair, out _);
        }

        foreach (var pair in _owedResubscribe.Keys.Where(pair => pair.Projection == identifier))
        {
            _owedResubscribe.TryRemove(pair, out _);
        }
    }
}
