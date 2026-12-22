// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Represents the observing state of an observer.
/// </summary>
/// <param name="appendedEventsQueues"><see cref="IAppendedEventsQueue"/> for the observer.</param>
/// <param name="eventStore"><see cref="EventStoreName"/> the state is for.</param>
/// <param name="namespace"><see cref="EventStoreNamespaceName"/> the state is for.</param>
/// <param name="eventSequenceId"><see cref="EventSequenceId"/> being observed.</param>
/// <param name="definitionState">Persistent state <see cref="ObserverDefinition"/> for the observer.</param>
/// <param name="eventSequence"><see cref="IEventSequence"/> for checking missed events.</param>
/// <param name="storage"><see cref="IStorage"/> for finding out whose events were missed.</param>
/// <param name="logger">Logger for logging.</param>
public class Observing(
    IAppendedEventsQueues appendedEventsQueues,
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    EventSequenceId eventSequenceId,
    IPersistentState<ObserverDefinition> definitionState,
    IEventSequence eventSequence,
    IStorage storage,
    ILogger<Observing> logger) : BaseObserverState
{
    AppendedEventsQueueSubscription? _subscription;

    /// <inheritdoc/>
    public override ObserverRunningState RunningState => ObserverRunningState.Active;

    /// <inheritdoc/>
    protected override IImmutableList<Type> AllowedTransitions => new[]
    {
        typeof(Routing),
        typeof(Replay),
        typeof(QuarantinedObserver),
        typeof(Disconnected),
        typeof(CatchingUpInFlight)
    }.ToImmutableList();

    /// <inheritdoc/>
    /// <remarks>
    /// Subscribing to the queue before reading the tail is load-bearing and must not be reordered.
    /// <see cref="IEventSequence.GetTailSequenceNumber"/> is served concurrently with an in-flight append, so it can
    /// report a tail from before that append commits. Because the subscription already exists by then, the appended
    /// event is delivered live and the stale-low tail costs nothing. Reading the tail first would reopen the gap it is
    /// meant to close: an append committing between the read and the subscribe is enqueued to a queue this observer is
    /// not yet subscribed to, and the missed-events check below - run against the older tail - would not see it either.
    /// </remarks>
    public override async Task<ObserverState> OnEnter(ObserverState state)
    {
        using var scope = logger.BeginObservingScope(state, eventStore, @namespace, eventSequenceId);
        logger.Entering();

        logger.SubscribingToStream(state.NextEventSequenceNumber);

        var subscription = await Observer.GetSubscription();
        await SubscribeForLiveDelivery(state, subscription);

        // Only check for missed events when there is no active catch-up in progress.
        // When partitions are being caught up, the catch-up job handles historical events
        // while the queue subscription handles new events arriving in real time.
        // Events of failed partitions are left to their retry jobs, but one of another partition appended before the queue
        // subscription has nobody else to tell about it (#7007).
        // An observer waking from a durable subscription reads and delivers what is waiting after its cursor itself, right after
        // it entered this state and with the queue subscription already taken, so it is not sent back to routing for it here.
        if (StateMachine is Observer observer)
        {
            if (observer.IsResumingFromDormancy || observer.HasLiveHandoff) return state;
            if (observer.IsWalkingEveryPartition)
            {
                if (!await observer.HasOutstandingCatchUpWalk()) await StateMachine.TransitionTo<Routing>();
                return state;
            }
        }

        if (state.CatchingUpPartitions.Count == 0 && !await Observer.IsPreparingCatchup() && !await Observer.IsCatchUpBackedOff())
        {
            var tailSequenceNumber = await eventSequence.GetTailSequenceNumber();
            if (tailSequenceNumber.IsActualValue && state.NextEventSequenceNumber.IsActualValue && state.NextEventSequenceNumber <= tailSequenceNumber)
            {
                var eventTypes = subscription.IsSubscribed ? subscription.EventTypes : EventTypeSet.From(definitionState.State.EventTypes);
                var nextUnhandled = await eventSequence.GetNextSequenceNumberGreaterOrEqualTo(state.NextEventSequenceNumber, eventTypes.ToList());
                if (nextUnhandled.Match(n => n.IsActualValue, _ => false) && await AreMissedEventsForCatchUp(state, eventTypes))
                {
                    logger.EventsMissedAfterSubscription(state.NextEventSequenceNumber, tailSequenceNumber);
                    await StateMachine.TransitionTo<Routing>();
                }
            }
        }

        return state;
    }

    /// <summary>
    /// Installs the live queue subscription for the current observer binding.
    /// </summary>
    /// <param name="state">The observer state.</param>
    /// <param name="subscription">The active subscription.</param>
    /// <returns>Awaitable task.</returns>
    internal async Task SubscribeForLiveDelivery(ObserverState state, ObserverSubscription subscription)
    {
        var key = new ObserverKey(state.Identifier, eventStore, @namespace, eventSequenceId);

        // An observer subscribed to all events has no event types in its definition - it covers types that do not
        // exist yet - so subscribing it by that empty list would deliver it nothing at all while it is observing.
        _subscription = state.SubscribesToAllEvents
            ? await appendedEventsQueues.SubscribeToAllEventTypes(key, subscription.Filters)
            : await appendedEventsQueues.Subscribe(key, EventTypeSet.From(definitionState.State.EventTypes), subscription.Filters);
    }

    /// <summary>
    /// Leaves the appended events queue without leaving the state, so that nothing about the observer is written.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// For an activation that is going away while the stored state is still the right one: the observer is dormant and the queue
    /// could not keep its entry, so it only has to stop being delivered to.
    /// </remarks>
    internal async Task LeaveQueue()
    {
        if (_subscription is null)
        {
            return;
        }

        var subscription = _subscription;
        _subscription = null;
        await appendedEventsQueues.Unsubscribe(subscription);
    }

    /// <inheritdoc/>
    protected override async Task<ObserverState> Leave(ObserverState state)
    {
        await LeaveQueue();
        return state;
    }

    async Task<bool> AreMissedEventsForCatchUp(ObserverState state, EventTypeSet eventTypes)
    {
        if (!await Observer.HasFailedPartitions()) return true;

        try
        {
            var key = new ObserverKey(state.Identifier, eventStore, @namespace, eventSequenceId);
            return await HealthyPartitions.HaveEventsFrom(state.NextEventSequenceNumber, Observer, storage, key, ObserverReaderScope.For(state.SubscribesToAllEvents, eventTypes));
        }
        catch (Exception exception)
        {
            // Routing assumes there is work when it cannot tell. Doing so here would route back and forth; the watchdog looks again.
            logger.CouldNotDetermineMissedEvents(exception);
            return false;
        }
    }
}
