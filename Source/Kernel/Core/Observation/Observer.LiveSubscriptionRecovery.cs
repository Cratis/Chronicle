// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// What the observer last routed for to rejoin its queue, or null when a catch-up moved it or a replay started since.
    /// </summary>
    QueueRejoin? _lastQueueRejoin;

    /// <summary>
    /// Gets or sets the moment from which a catch-up that produced no work may be tried again. This property is for testing purposes only.
    /// </summary>
    internal DateTimeOffset CatchUpBackoffUntil
    {
        get => _catchUpBackoffUntil;
        set => _catchUpBackoffUntil = value;
    }

    /// <summary>
    /// Settles the observer in observing after a catch-up that moved nothing, and restores a lost queue subscription.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Restoring the subscription routes the observer, which starts a catch-up at once when an event is waiting. That is right
    /// the first time, since the event may have been appended after the concluded catch-up read. When the same event still
    /// waits after that, the backoff stands (#7078). A missing subscription is left out until then as well: the queue would find the
    /// waiting event as a gap at the next append, drop the subscription and start another catch-up. The retry after the backoff
    /// routes, which restores the subscription and checks for missed events. That wait is never longer than a watchdog interval,
    /// because the observer gets no live events in the meantime.
    /// </remarks>
    async Task SettleCatchUpInObserving()
    {
        if (State.RunningState == ObserverRunningState.Replaying) return;
        ResumeLiveDeliveryAfterWalk();
        await DrainCatchUpPartitionReplays();
        await TransitionTo<Observing>();

        var epoch = _catchUpOwnershipEpoch;
        var subscription = _subscription;
        var position = State.NextEventSequenceNumber;
        if (await _appendedEventsQueues.IsSubscribed(_observerKey)) return;
        var waiting = await FindEventWaitingForCatchUp();

        // CaughtUp interleaves, so a newer catch-up, a replay, a fast forward or an unsubscribe may own the observer once the
        // lookup returns. Most of them settle the observer themselves, but a stale report concludes nothing and a fast forward
        // that finds the observer at the tail, or fails, does not route. A kept backoff has to end soon for those.
        if (!CanRetryCatchUp(epoch) || _isFastForwarding)
        {
            var staysSubscribed = _subscription.IsSubscribed && !IsCatchUpEnded() && State.RunningState != ObserverRunningState.Replaying;
            if (staysSubscribed && _catchUpBackoffUntil != default) LimitCatchUpBackoffToWatchdogInterval();
            return;
        }

        if (position != State.NextEventSequenceNumber || !ReferenceEquals(subscription, _subscription))
        {
            // The answer is about a position or subscription the observer has left. Losing one of several client instances
            // changes the subscription without routing, so a kept backoff has to end soon: it ends with a route, which looks again.
            if (_catchUpBackoffUntil != default) LimitCatchUpBackoffToWatchdogInterval();
            return;
        }

        if (waiting is null || (waiting.IsActualValue && IsSameQueueRejoin(waiting)))
        {
            LimitCatchUpBackoffToWatchdogInterval();
            logger.KeepingCatchUpBackoffWithoutQueueSubscription(State.NextEventSequenceNumber);
            return;
        }

        // Observing ignores a transition to itself; routing re-enters it and restores the queue subscription.
        // Clear backoff so Observing checks for events appended before the restored subscription.
        _lastQueueRejoin = new(_subscription, waiting);
        _catchUpBackoffUntil = default;
        await TransitionTo<Routing>();
    }

    /// <summary>
    /// Gets whether the observer already routed for an event under its current subscription.
    /// </summary>
    /// <param name="waiting">The event waiting now.</param>
    /// <returns>True if it did, false if the event or the subscription is another one.</returns>
    bool IsSameQueueRejoin(EventSequenceNumber waiting) =>
        _lastQueueRejoin is { } last && last.Waiting == waiting && ReferenceEquals(last.Subscription, _subscription);

    void LimitCatchUpBackoffToWatchdogInterval()
    {
        var limit = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(Math.Max(_watchdogIntervalSeconds, 1));
        if (_catchUpBackoffUntil == default || _catchUpBackoffUntil > limit)
        {
            _catchUpBackoffUntil = limit;
        }
    }

    /// <summary>
    /// Finds the first event of the observer's types at or after its position.
    /// </summary>
    /// <returns>The event, <see cref="EventSequenceNumber.Unavailable"/> when none is waiting, or null when the lookup failed.</returns>
    async Task<EventSequenceNumber?> FindEventWaitingForCatchUp()
    {
        var next = State.NextEventSequenceNumber;
        try
        {
            var lookup = await _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(next, _subscription.EventTypes.ToList());
            if (lookup.TryGetError(out var error) && error != GetSequenceNumberError.NotFound)
            {
                logger.CatchUpEventLookupErrored(next, error);
                return null;
            }

            return lookup.Match(number => number, _ => EventSequenceNumber.Unavailable);
        }
        catch (Exception exception)
        {
            logger.CatchUpEventLookupFailed(next, exception);
            return null;
        }
    }

    /// <summary>
    /// Represents a route taken to rejoin the queue.
    /// </summary>
    /// <param name="Subscription">The subscription the observer had.</param>
    /// <param name="Waiting">The event that was waiting, or <see cref="EventSequenceNumber.Unavailable"/> when none was.</param>
    sealed record QueueRejoin(ObserverSubscription Subscription, EventSequenceNumber Waiting);
}
