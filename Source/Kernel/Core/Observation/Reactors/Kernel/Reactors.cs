// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;
using Cratis.Types;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Reactors.Kernel;

/// <summary>
/// Represents an implementation of <see cref="IReactors"/>.
/// </summary>
/// <param name="types">The <see cref="ITypes"/> to use for discovering reactors.</param>
/// <param name="localSiloDetails">The local silo details.</param>
/// <param name="clusterMembership">The cluster membership snapshot used to verify subscription owners.</param>
/// <param name="storage">The <see cref="IStorage"/> to use for working with underlying storage.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> to use for creating reactor grains.</param>
/// <param name="clusterReleases">The published releases for mixed-cluster handover.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">The clock used for subscription retry backoff.</param>
[Singleton]
public class Reactors(
    ITypes types,
    ILocalSiloDetails localSiloDetails,
    IClusterMembershipService clusterMembership,
    IStorage storage,
    IGrainFactory grainFactory,
    IClusterReleases clusterReleases,
    ILogger<Reactors> logger,
    TimeProvider? timeProvider = null) : IReactors, IAsyncDisposable
{
    readonly IEnumerable<Type> _reactorTypes = types.FindMultiple<IReactor>().Where(t => t != typeof(Reactor)).ToArray();
    readonly SemaphoreSlim _definitionWrites = new(1, 1);
    readonly ConcurrentDictionary<ObserverKey, Lazy<Task>> _registrations = new();
    readonly CancellationTokenSource _shutdown = new();
    readonly Lock _disposal = new();
    Task? _disposeTask;

    /// <inheritdoc/>
    public Task DiscoverAndRegister(EventStoreName eventStore, EventStoreNamespaceName namespaceName) =>
        DiscoverAndRegister(eventStore, namespaceName, CancellationToken.None);

    /// <inheritdoc/>
    public async Task DiscoverAndRegister(EventStoreName eventStore, EventStoreNamespaceName namespaceName, CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);
        cancellationToken = cancellation.Token;
        var subscribeMethod = GetType().GetMethod(nameof(Subscribe), BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var reactor in _reactorTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await (subscribeMethod
                .MakeGenericMethod(reactor)
                .Invoke(this, [eventStore, namespaceName, cancellationToken])! as Task)!;
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        lock (_disposal)
        {
            return new ValueTask(_disposeTask ??= StopDefinitionWrites());
        }
    }

    static bool MatchesSubscriber<TSubscriber>(ObserverSubscription subscription, ObserverKey key, EventTypeSet eventTypes) =>
        subscription is
        {
            Arguments: null,
            IsReplayable: false,
            Filters: null,
            Targets.Count: 0,
            GenerationDelivery: EventGenerationDelivery.Compatibility
        } &&
        subscription.ObserverKey == key && subscription.ObserverId == key.ObserverId &&
        subscription.SubscriberType == typeof(TSubscriber) && MatchesEventTypes(eventTypes, subscription.EventTypes);

    /// <summary>
    /// Checks whether the observer's definition and state allow keeping its existing subscription.
    /// </summary>
    /// <remarks>Routing and asynchronous catch-up report Unknown, which does not by itself mean setup failed.</remarks>
    /// <param name="information">The observer information.</param>
    /// <param name="key">The observer key.</param>
    /// <param name="eventTypes">The event types the reactor observes.</param>
    /// <returns>True when the existing subscription can be kept.</returns>
    static bool CanKeepDefinition(ObserverInformationSnapshot information, ObserverKey key, EventTypeSet eventTypes) =>
        information.IsSubscribed &&
        information.Definition is
        {
            Type: ObserverType.Reactor,
            Owner: ObserverOwner.Kernel,
            IsReplayable: false,
            GenerationDelivery: EventGenerationDelivery.Compatibility
        } definition &&
        definition.EventSequenceId == key.EventSequenceId && MatchesEventTypes(eventTypes, definition.EventTypes) &&
        information.State is
        {
            RunningState: ObserverRunningState.Active or ObserverRunningState.Unknown,
            AlertDisposition: AlertDisposition.Active,
            IsReplaying: false,
            ReplayingPartitions.Count: 0,
            SubscribesToAllEvents: false
        };

    static bool MatchesEventTypes(EventTypeSet expected, IEnumerable<EventType> existing) =>
        expected.Equals(existing) || expected.ToHashSet().SetEquals(existing);

    async Task StopDefinitionWrites()
    {
        // Cancel queued admissions, then let the admitted storage operation release its lease before
        // disposing the semaphore. Disposing while a write is in flight would mask its result on Release.
        await _shutdown.CancelAsync();
        await _definitionWrites.WaitAsync();
        _definitionWrites.Dispose();
        _shutdown.Dispose();
        GC.SuppressFinalize(this);
    }

    async Task Subscribe<TReactor>(EventStoreName eventStore, EventStoreNamespaceName namespaceName, CancellationToken cancellationToken)
        where TReactor : IReactor
    {
        var system = typeof(TReactor).IsSystemEventStoreOnly();
        if (system && eventStore != EventStoreName.System)
        {
            return;
        }

        var defaultNamespaceOnly = typeof(TReactor).IsDefaultNamespaceOnly();
        if (defaultNamespaceOnly && namespaceName != EventStoreNamespaceName.Default)
        {
            return;
        }

        var reactorType = typeof(TReactor);
        var key = new ObserverKey(
            $"$system.{reactorType.GetReactorId()}",
            eventStore,
            namespaceName,
            reactorType.GetEventSequenceId());

        var registration = new Lazy<Task>(() => Task.Run(() => Register<TReactor>(key, cancellationToken)));
        var inFlight = _registrations.GetOrAdd(key, registration);

        // The admitted registration retains its original cancellation checkpoints. Other callers can
        // stop waiting without cancelling that registration.
        await (ReferenceEquals(registration, inFlight) ? inFlight.Value : inFlight.Value.WaitAsync(cancellationToken));
    }

    async Task Register<TReactor>(ObserverKey key, CancellationToken cancellationToken)
        where TReactor : IReactor
    {
        try
        {
            var eventTypes = EventTypeSet.From(typeof(TReactor).GetEventTypes());
            await SaveDefinition(key, eventTypes, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await SubscribeObserver<TReactor>(key, eventTypes, cancellationToken);
        }
        finally
        {
            _registrations.TryRemove(key, out _);
        }
    }

    async Task SaveDefinition(ObserverKey key, EventTypeSet eventTypes, CancellationToken cancellationToken)
    {
        var reactorDefinition = new ReactorDefinition(
            key.ObserverId,
            ReactorOwner.Kernel,
            key.EventSequenceId,
            eventTypes.Select(et => new EventTypeWithKeyExpression(et, WellKnownExpressions.EventSourceId)).ToArray(),
            false);

        // Definitions belong to the event store, not the namespace. Concurrent tenant startup must
        // not rewrite identical metadata for every tenant. Keep the read/check/write bounded per silo;
        // do not cache success across stores, activations or failed writes.
        cancellationToken.ThrowIfCancellationRequested();
        await _definitionWrites.WaitAsync(cancellationToken);
        try
        {
            var definitions = storage.GetEventStore(key.EventStore).Reactors;
            var existing = await definitions.Has(reactorDefinition.Identifier)
                ? await definitions.Get(reactorDefinition.Identifier)
                : null;
            if (existing is null ||
                existing.Owner != reactorDefinition.Owner ||
                existing.EventSequenceId != reactorDefinition.EventSequenceId ||
                existing.IsReplayable != reactorDefinition.IsReplayable ||
                !existing.EventTypes.SequenceEqual(reactorDefinition.EventTypes) ||
                (existing.Tags?.Any() ?? false) ||
                (existing.Filters is { } filters &&
                    (filters.Tags.Any() ||
                     (filters.EventSourceType is not null && filters.EventSourceType != EventSourceType.Unspecified) ||
                     filters.EventStreamType is { IsAll: false })))
            {
                await definitions.Save(reactorDefinition);
            }
        }
        finally
        {
            _definitionWrites.Release();
        }
    }

    async Task SubscribeObserver<TReactor>(ObserverKey key, EventTypeSet eventTypes, CancellationToken cancellationToken)
        where TReactor : IReactor
    {
        var observer = grainFactory.GetGrain<IObserver>(key);
        var localSilo = localSiloDetails.SiloAddress;
        ExceptionDispatchInfo? original = null;
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await HasMatchingSubscription<IReactorObserverSubscriber<TReactor>>(observer, key, eventTypes, localSilo)) return;

                cancellationToken.ThrowIfCancellationRequested();
                await observer.Ensure();
                await observer.Subscribe<IReactorObserverSubscriber<TReactor>>(ObserverType.Reactor, eventTypes, localSilo, null, false);
                return;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested && exception is not OperationCanceledException && clusterReleases.Summarize().IsMixed)
            {
                original ??= ExceptionDispatchInfo.Capture(exception);
                if (attempt >= 3) original.Throw();
                logger.RetryingMixedReleaseSubscription(attempt, clusterReleases.Summarize().ToString());
                await Task.Delay(TimeSpan.FromMilliseconds(100), timeProvider ?? TimeProvider.System, cancellationToken);
            }
        }
    }

    async Task<bool> HasMatchingSubscription<TSubscriber>(IObserver observer, ObserverKey key, EventTypeSet eventTypes, SiloAddress localSilo)
        where TSubscriber : IObserverSubscriber
    {
        if (!await observer.IsSubscriptionEstablished()) return false;

        var subscription = await observer.GetSubscription();
        if (!MatchesSubscriber<TSubscriber>(subscription, key, eventTypes) || !HasActiveLocalOwner(subscription, localSilo)) return false;

        var information = await observer.GetInformation();
        if (!CanKeepDefinition(information, key, eventTypes) ||
            await observer.IsObserverQuarantined() ||
            await observer.HasFailedPartitions())
        {
            return false;
        }

        return !await HasNoCatchUpInFlight(observer, information) || await IsOnAppendedEventsQueue(key);
    }

    /// <summary>
    /// Checks whether nothing but its appended-events queue subscription drives the observer forward.
    /// </summary>
    /// <remarks>
    /// The queue can drop that subscription behind the observer's back when it spills to catch-up, and routing can
    /// return in <see cref="ObserverRunningState.Unknown"/> without a subscription when its next-event lookup fails.
    /// Unless catch-up is confirmed in flight, the observer must still be on the queue to be skipped. Catching-up
    /// observers are re-subscribed when catch-up concludes.
    /// </remarks>
    /// <param name="observer">The observer.</param>
    /// <param name="information">The observer information.</param>
    /// <returns>True when no catch-up is in flight for the observer.</returns>
    async Task<bool> HasNoCatchUpInFlight(IObserver observer, ObserverInformationSnapshot information) =>
        information.State.CatchingUpPartitions.Count == 0 &&
        !await observer.IsPreparingCatchup();

    Task<bool> IsOnAppendedEventsQueue(ObserverKey key) =>
        grainFactory.GetGrain<IAppendedEventsQueues>(new EventSequenceKey(key.EventSequenceId, key.EventStore, key.Namespace))
            .IsSubscribed(key);

    bool HasActiveLocalOwner(ObserverSubscription subscription, SiloAddress localSilo) =>
        clusterMembership.CurrentSnapshot.Members.TryGetValue(subscription.SiloAddress, out var owner) &&
        owner.Status == SiloStatus.Active && subscription.SiloAddress.Equals(localSilo);
}
