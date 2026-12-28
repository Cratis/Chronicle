// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences;

/// <content>
/// Verifies filtered continuity when a subscription enters live delivery, and again when the hand-over of events was
/// interrupted, before partition or page dispatch.
/// </content>
public partial class AppendedEventsQueue
{
    /// <summary>
    /// Each (re)subscription has a new identity. Once its first dispatch has no hole, the ordered lane owns
    /// every later matching event until it is closed by unsubscribe/spill, or until the hand-over of events was
    /// interrupted. Weak keys do not retain old epochs.
    /// </summary>
    readonly ConditionalWeakTable<AppendedEventsQueueObserverSubscription, VerifiedLiveStart> _verifiedLiveStarts = new();

    /// <summary>
    /// The number every subscription has to be verified through since the latest interruption. Events stored before it may
    /// never have reached this queue, so a subscription verified only through a lower number has to be verified again. Guarded by the subscriptions lock.
    /// </summary>
    EventSequenceNumber _verifyThrough = EventSequenceNumber.First;

    /// <inheritdoc/>
    public Task VerifyLiveDeliveryThrough(EventSequenceNumber sequenceNumber)
    {
        lock (_subscriptionsLock)
        {
            if (sequenceNumber > _verifyThrough) _verifyThrough = sequenceNumber;
        }

        return Task.CompletedTask;
    }

    static EventType[]? LiveGapEventTypes(AppendedEventsQueueObserverSubscription subscription) => subscription.AllEventTypes
        ? null
        : [.. subscription.EventTypeIdSet.Append(GlobalEventTypes.Redaction).Distinct().Select(id => new EventType(id, EventTypeGeneration.First))];

    void RegisterLiveSubscription(AppendedEventsQueueObserverSubscription subscription)
    {
        // Subscribe holds the subscriptions lock. Retarget an existing lane immediately, not only when the
        // next batch is routed, so an in-flight read cannot certify the replaced subscription's filters.
        _subscriptions.Add(subscription);
        if (_lanes.TryGetValue(subscription.ObserverKey, out var lane)) lane.Subscription = subscription;
    }

    /// <summary>
    /// The delivery every live lane is created with: no event reaches the observer before its subscription proved a gap-free
    /// live start. Lanes are the only live-dispatch path, and a lazily rung observer re-enters through a new subscription.
    /// </summary>
    /// <param name="lane">The <see cref="AppendedEventsQueueObserverLane"/> of the observer.</param>
    /// <param name="events">The events, in sequence order.</param>
    /// <returns>Awaitable task.</returns>
    async Task DeliverVerifiedLiveEvents(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events)
    {
        var undelivered = await VerifyLiveStart(lane, events) is { } subscription
            ? await DeliverToObserver(lane, events, subscription)
            : events;
        lane.ReportDiscarded(undelivered);
    }

    async Task<AppendedEventsQueueObserverSubscription?> VerifyLiveStart(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events)
    {
        if (_storage is null) return CurrentSubscriptionOf(lane);
        while (!lane.IsClosed && !_catchupCancellationToken.IsCancellationRequested)
        {
            var subscription = CurrentSubscriptionOf(lane);
            var result = await TryVerifySubscriptionStart(lane, events, subscription);
            if (result.HasValue) return result.Value ? subscription : null;
        }

        return null;
    }

    async Task<bool?> TryVerifySubscriptionStart(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events, AppendedEventsQueueObserverSubscription subscription)
    {
        try
        {
            lock (_subscriptionsLock)
            {
                if (ReferenceEquals(subscription, lane.Subscription) && _verifiedLiveStarts.TryGetValue(subscription, out var verified) && verified.Through >= _verifyThrough) return true;
            }

            return await VerifySubscriptionStart(lane, events, subscription);
        }
        catch (OperationCanceledException) when (_catchupCancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            lock (_subscriptionsLock)
            {
                if (!ReferenceEquals(subscription, lane.Subscription)) return null;
                SpillFailedSubscriptionToCatchup(subscription, [.. events]);
            }

            LaneFailed(exception);
            return false;
        }
    }

    async Task<bool?> VerifySubscriptionStart(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events, AppendedEventsQueueObserverSubscription subscription)
    {
        var state = await lane.Observer.GetState();
        if (state is not { RunningState: ObserverRunningState.Active, NextEventSequenceNumber.IsActualValue: true })
        {
            return CompleteLiveStart(lane, subscription, null, null);
        }

        // Eligibility is by sequence number alone: every event at or past the cursor is dispatched, and the observer
        // advances its cursor past a run even when none of it matches (an inapplicable run). A replacement subscription
        // whose filters exclude the whole queued batch must therefore still be verified up to the batch's last event.
        var eligible = events.Where(@event => @event.Context.SequenceNumber >= state.NextEventSequenceNumber).ToArray();
        if (eligible.Length == 0) return CompleteLiveStart(lane, subscription, null, null);

        var gap = await FindLiveStartGap(subscription, state.NextEventSequenceNumber, eligible);
        return CompleteLiveStart(lane, subscription, eligible[^1].Context.SequenceNumber, gap);
    }

    bool? CompleteLiveStart(AppendedEventsQueueObserverLane lane, AppendedEventsQueueObserverSubscription subscription, EventSequenceNumber? through, LiveStartGap? gap)
    {
        lock (_subscriptionsLock)
        {
            if (lane.IsClosed) return false;
            if (!ReferenceEquals(subscription, lane.Subscription)) return null;
            if (gap is not null)
            {
                // Partition recovery does not prove every matching hole belongs to that partition. Conservatively
                // stop live delivery; normal catch-up acquires/adopts ownership without trusting the later batch.
                LogLiveStartSpill(subscription, gap);
                SpillLaggingSubscriptionToCatchup(subscription, AppendedEventsQueueSpillReasons.LiveDeliveryGap);
                return false;
            }

            // A stale-only batch (or an inactive observer) proves no new boundary and must not consume the check.
            if (through is not null) _verifiedLiveStarts.AddOrUpdate(subscription, new(through));
            return true;
        }
    }

    void LogLiveStartSpill(AppendedEventsQueueObserverSubscription subscription, LiveStartGap gap)
    {
        try
        {
            if (!_logger.IsEnabled(LogLevel.Warning)) return;
            var liveSequences = SequenceDescriptions.Of(gap.Eligible);
            _logger.LiveStartDeliveryGap(subscription.ObserverKey, gap.From, gap.Eligible[0].Context.SequenceNumber, gap.Eligible[^1].Context.SequenceNumber, gap.Missing, RuntimeHelpers.GetHashCode(subscription), liveSequences);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Diagnostics must not prevent spill recovery.
        }
    }

    async Task<LiveStartGap?> FindLiveStartGap(AppendedEventsQueueObserverSubscription subscription, EventSequenceNumber from, AppendedEvent[] eligible)
    {
        var last = eligible[^1].Context.SequenceNumber;
        if (from >= last) return null;
        var delivered = eligible.Select(@event => @event.Context.SequenceNumber).ToHashSet();
        var storage = _storage!.GetEventStore(_eventSequenceKey.EventStore)
            .GetNamespace(_eventSequenceKey.Namespace).GetEventSequence(_eventSequenceKey.EventSequenceId);
        using var cursor = await storage.GetRange(
            from,
            last - 1,
            eventSourceId: null,
            eventTypes: LiveGapEventTypes(subscription),
            tags: subscription.Filters?.Tags.Select(tag => new Tag(tag)),
            eventSourceType: subscription.Filters?.EventSourceType,
            eventStreamType: subscription.Filters?.EventStreamType,
            cancellationToken: _catchupCancellationToken);
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                // Coalescing can also hide a hole between two new events in the same batch. Already-present
                // live events are not holes, but every other stored match must be recovered before dispatch.
                if (MatchesSubscription(subscription, @event) && !delivered.Contains(@event.Context.SequenceNumber))
                {
                    return new(from, eligible, @event.Context.SequenceNumber);
                }
            }
        }

        _catchupCancellationToken.ThrowIfCancellationRequested();
        return null;
    }

    /// <summary>
    /// The first stored matching event absent from the live batch, with the cursor and batch boundaries used to find it.
    /// </summary>
    /// <param name="From">The observer's next event sequence number.</param>
    /// <param name="Eligible">The cursor-eligible live events, ending just beyond the probed range.</param>
    /// <param name="Missing">The first missing matching event sequence number returned by storage.</param>
    sealed record LiveStartGap(EventSequenceNumber From, AppendedEvent[] Eligible, EventSequenceNumber Missing);

    /// <summary>
    /// Cache the proven no-gap boundary for this subscription epoch. Subsequent batches need no storage/state
    /// or namespace-wide job lookup until the hand-over is interrupted: the lane is serial, and a spill closes it before a hole can be crossed.
    /// </summary>
    /// <param name="Through">The last cursor-eligible live sequence number verified against the observer's cursor.</param>
    sealed record VerifiedLiveStart(EventSequenceNumber Through);
}
