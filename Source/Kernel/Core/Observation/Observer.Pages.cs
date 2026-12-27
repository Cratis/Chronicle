// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Partial for delivering a page of events spanning partitions to a subscriber in one call and settling each partition on its own.
/// </content>
public partial class Observer
{
    readonly Dictionary<Key, PrefetchedDelivery> _prefetchedPartitions = [];
    EventSequenceNumber? _pageFloor;
    PageSettlement? _settlingPage;

    /// <inheritdoc/>
    public async Task HandlePage(IReadOnlyList<ObserverPartitionBatch> batches)
    {
        await BackfillBeforeLiveDelivery();
        var merged = MergeByPartition(batches);
        if (merged.Count <= 1 || !_subscription.DeliversPartitionPages)
        {
            foreach (var batch in batches)
            {
                await Handle(batch.Partition, batch.Events);
            }

            return;
        }

        // The cursor is single, but the partitions of a page are settled one at a time in whatever order. Every partition is filtered
        // against where the cursor stood when the page arrived, and settling only ever moves the cursor forward.
        using var delivery = BeginLiveDelivery();
        _pageFloor = State.NextEventSequenceNumber;
        var page = new PageSettlement();
        foreach (var batch in merged)
        {
            var first = batch.Events.FirstOrDefault(_ => _.Context.SequenceNumber >= State.NextEventSequenceNumber);
            if (first is not null) page.Pending.Add(batch.Partition, first.Context.SequenceNumber);
        }

        _settlingPage = page;
        RefreshPageWriteLimit();
        try
        {
            await DeliverPage(merged);
            foreach (var batch in merged.OrderBy(_ => _.Events[0].Context.SequenceNumber))
            {
                await BackfillBeforeLiveDelivery();
                await HandleLiveRun(batch.Partition, batch.Events, handoff: null, page);
            }
        }
        finally
        {
            // Before anything is awaited: whatever routes or writes next has to start at the first event the page leaves behind.
            LowerCursorToPendingPageEvent();
            _settlingPage = null;
            RefreshPageWriteLimit();
            _pageFloor = null;
            _prefetchedPartitions.Clear();
        }

        // The last partition of the page may have written nothing, which leaves the position stored for it behind the cursor.
        if (IsObserverLive() && page.LastStoredNext is { } stored && stored < State.NextEventSequenceNumber)
        {
            await WriteProgressStateDebounced();
        }
    }

    static List<ObserverPartitionBatch> MergeByPartition(IReadOnlyList<ObserverPartitionBatch> batches)
    {
        var merged = new List<ObserverPartitionBatch>();
        var indexes = new Dictionary<Key, int>();
        foreach (var batch in batches)
        {
            if (indexes.TryGetValue(batch.Partition, out var index))
            {
                merged[index] = merged[index] with { Events = [.. merged[index].Events, .. batch.Events] };
                continue;
            }

            indexes[batch.Partition] = merged.Count;
            merged.Add(batch);
        }

        return merged;
    }

    static List<List<ObserverPartitionBatch>> WithinLiveBudget(Observers configuration, IReadOnlyList<ObserverPartitionBatch> candidates)
    {
        // Partitions are taken in the order they arrived and cut into pages that each stay within the live delivery budget. A
        // partition larger than the budget is never part of a page, so it does not keep the partitions around it apart: Handle
        // hands it to catch-up, as it does any single partition over the budget. A partition left on its own is delivered by Handle.
        var pages = new List<List<ObserverPartitionBatch>>();
        var current = new List<ObserverPartitionBatch>();
        var events = 0;
        foreach (var candidate in candidates.Where(_ => !ExceedsLiveBudget(configuration, _.Events.Count)))
        {
            if (current.Count > 0 && ExceedsLiveBudget(configuration, events + candidate.Events.Count))
            {
                pages.Add(current);
                current = [];
                events = 0;
            }

            current.Add(candidate);
            events += candidate.Events.Count;
        }

        pages.Add(current);
        return [.. pages.Where(_ => _.Count > 1 && !ExceedsLiveBudget(configuration, _.Sum(batch => batch.Events.Count)))];
    }

    static AppendedEvent[] WithoutCopies(AppendedEvent[] events)
    {
        // The same event can be queued twice before a delivery. The events are in sequence order, so copies are next to each other.
        // The array belongs to this page and is compacted in place; only one that held copies is allocated again.
        var count = 0;
        foreach (var appendedEvent in events)
        {
            if (count == 0 || events[count - 1].Context.SequenceNumber != appendedEvent.Context.SequenceNumber)
            {
                events[count++] = appendedEvent;
            }
        }

        return count == events.Length ? events : events[..count];
    }

    void SettlePagePartition(PageSettlement? page, Key partition)
    {
        if (page is not null && ReferenceEquals(_settlingPage, page) && page.Pending.Remove(partition)) RefreshPageWriteLimit();
    }

    /// <summary>
    /// Settles what the subscriber handled of a partition. Events after the last one it reports as handled stay pending.
    /// </summary>
    /// <param name="page">The page being settled, if any.</param>
    /// <param name="partition">The partition the answer is for.</param>
    /// <param name="events">The events that were delivered, in sequence order.</param>
    /// <param name="result">The answer of the subscriber.</param>
    void SettleHandledPageEvents(PageSettlement? page, Key partition, AppendedEvent[] events, ObserverSubscriberResult result)
    {
        if (page is null || !ReferenceEquals(_settlingPage, page)) return;

        // An accepted delivery without a position counts as delivered (#4748). Any other answer without one handled nothing.
        if (!result.HandledAnyEvents && result.State != ObserverSubscriberState.Ok) return;
        var rest = result.HandledAnyEvents ? events.FirstOrDefault(_ => _.Context.SequenceNumber > result.LastSuccessfulObservation) : null;
        if (rest is null)
        {
            SettlePagePartition(page, partition);
        }
        else if (page.Pending.ContainsKey(partition))
        {
            page.Pending[partition] = rest.Context.SequenceNumber;
            RefreshPageWriteLimit();
        }
    }

    /// <summary>
    /// Gets whether something that survives a restart delivers the events of a partition.
    /// </summary>
    /// <param name="partition">The partition to check.</param>
    /// <returns>True if a job holds the partition or its failure is recorded.</returns>
    bool HasStoredOwner(Key partition) =>
        IsObserverLive() && (IsHeldByCatchUp(partition) || State.ReplayingPartitions.Contains(partition) || Failures.IsFailed(partition));

    /// <summary>
    /// Gets whether the events of a partition that does not take live delivery are delivered by something that survives a restart.
    /// </summary>
    /// <param name="partition">The partition that was refused.</param>
    /// <param name="events">The events of the partition in the page.</param>
    /// <returns>True if the page does not have to keep the events pending.</returns>
    bool RefusedEventsHaveOwner(Key partition, IEnumerable<AppendedEvent> events)
    {
        if (!IsObserverLive() || !_subscription.IsSubscribed || !IsActiveAndNotQuarantined()) return false;
        var floor = _pageFloor ?? State.NextEventSequenceNumber;
        var refused = events
            .Where(_ => _.Context.SequenceNumber >= floor && IsOfInterest(_subscription, State.SubscribesToAllEvents, _))
            .Select(_ => _.Context.SequenceNumber)
            .ToArray();
        if (refused.Length == 0) return true;
        if (Failures.IsFailed(partition)) return RetryReadsFrom(partition, refused[0]);

        // The catch-up that follows a partition replay reads from where the replay started to hold events back.
        if (State.ReplayingPartitions.Contains(partition)) return true;
        return HeldBackPersistenceAllowed && _heldBackDeliveries.TryGetValue(partition, out var range) && refused[0] >= range.First && refused[^1] <= range.Last;
    }

    void RefreshPageWriteLimit()
    {
        var limit = _settlingPage is { Pending.Count: > 0 } page ? page.Pending.Values.Min()! : null;
        if (State.PageWriteLimit != limit) State = State with { PageWriteLimit = limit };
    }

    void LowerCursorToPendingPageEvent()
    {
        // A state a transition returned can carry an older limit or none.
        RefreshPageWriteLimit();
        if (State.PageWriteLimit is not { } pending || pending >= State.NextEventSequenceNumber) return;
        ForgetPartitionProgress();
        State = State with { NextEventSequenceNumber = pending };
        RecordedHandlingState();
    }

    EventSequenceNumber CursorAfter(EventSequenceNumber candidate) =>
        _pageFloor is null || candidate > State.NextEventSequenceNumber ? candidate : State.NextEventSequenceNumber;

    EventSequenceNumber TailAfter(EventSequenceNumber candidate) =>
        _pageFloor is null || State.TailEventSequenceNumber == EventSequenceNumber.Unavailable || candidate > State.TailEventSequenceNumber ? candidate : State.TailEventSequenceNumber;

    async Task DeliverPage(IReadOnlyList<ObserverPartitionBatch> batches)
    {
        var candidates = FindPageCandidates(batches);
        if (candidates.Count < 2)
        {
            return;
        }

        // A page goes to one subscriber, while each partition is kept with the client instance the subscription selects for it.
        // Partitions are therefore paged with the others that go to the same instance, never moved to another one.
        var configuration = await configurationProvider.GetFor(_observerKeyText);
        var byTarget = candidates.GroupBy(_ =>
        {
            var target = subscriberSelector.Select(_subscription, _.Partition);
            return (target.SiloAddress, Connection: target.ConnectedClient?.ConnectionId);
        });
        foreach (var page in byTarget.SelectMany(_ => WithinLiveBudget(configuration, [.. _])))
        {
            await DeliverPageWithinBudget(page, configuration);
            if (!_observerExists)
            {
                return;
            }
        }
    }

    async Task DeliverPageWithinBudget(List<ObserverPartitionBatch> candidates, Observers configuration)
    {
        logger.DeliveringPage(candidates.Sum(_ => _.Events.Count), candidates.Count);

        // Every partition of the page is in flight until it is settled, and that is made durable before the subscriber sees any of it,
        // so a silo that dies in between drives catch-up on the next activation.
        State = State with { InFlightPartitions = new HashSet<Key>(State.InFlightPartitions.Concat(candidates.Select(_ => _.Partition))) };
        RecordedHandlingState();
        await WriteStateAsync(ObserverStateWriteCause.InFlightMarker);
        if (!_observerExists)
        {
            return;
        }

        DeliveryFenceContext? fence = null;
        using (new WriteSuspension(this))
        {
            // The partitions are settled one at a time with a span each after this. The subscriber sees the page once, before any of them.
            using var span = activitySource.DeliverPage();
            var activity = span?.Activity;
            activity?.Tag(_observerKey);
            activity?.Tag(Definition.Type);
            activity?.TagEventCount(candidates.Sum(_ => _.Events.Count));
            try
            {
                var decrypted = new List<ObserverPartitionBatch>();
                foreach (var candidate in candidates)
                {
                    decrypted.Add(candidate with { Events = await DecryptEvents(candidate.Events) });
                }

                var subscriberTimeout = GetLiveSubscriberTimeout(configuration.GetSubscriberTimeout());
                var hold = await GetClientDeliveryHold();
                var target = subscriberSelector.Select(_subscription, candidates[0].Partition);
                var subscriber = (IObserverPartitionPageSubscriber)GrainFactory.GetGrain(_subscription.SubscriberType, _subscription.GetSubscriberKeyFor(ObserverSubscriberKey.AllPartitions, target.SiloAddress));
                var context = new ObserverSubscriberContext(target.ConnectedClient ?? _subscription.Arguments)
                {
                    Origin = ObservationOrigin.Live,
                    TraceParent = TraceParentOf(activity)
                }.WithDeadlines(subscriberTimeout, hold, _clock);
                fence = AbandonedDeliveryDrain.Capture(_subscription, ObserverSubscriberKey.AllPartitions, target, context);
                var pageResult = await subscriber.OnNextPartitionsWithin(subscriberTimeout, decrypted, context, SubscriberCallMeasurement);
                foreach (var candidate in candidates)
                {
                    _prefetchedPartitions[candidate.Partition] = pageResult.Results.TryGetValue(candidate.Partition, out var result)
                        ? new(result, null, fence, candidate.Events)
                        : new(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The subscriber did not answer for the partition"), null, fence, candidate.Events);
                }
            }
            catch (Exception ex)
            {
                activity?.RecordFailure(ex);
                foreach (var candidate in candidates)
                {
                    _prefetchedPartitions[candidate.Partition] = new(null, ex, fence, candidate.Events);
                }
            }
        }
    }

    List<ObserverPartitionBatch> FindPageCandidates(IReadOnlyList<ObserverPartitionBatch> batches)
    {
        var candidates = new List<ObserverPartitionBatch>();
        var floor = _pageFloor ?? State.NextEventSequenceNumber;
        var now = _clock.GetUtcNow();
        foreach (var batch in batches)
        {
            var events = WithoutCopies(batch.Events.Where(_ => _.Context.SequenceNumber >= floor && !WasDeliveredByPartitionJob(batch.Partition, _)).ToArray());
            if (events.Length == 0 ||
                !ShouldHandleEvent(batch.Partition) ||
                _deliveryFences.IsHeld(batch.Partition, now) ||
                (!State.SubscribesToAllEvents && !events.Any(_ => _subscription.EventTypes.Any(et => et.Id == _.Context.EventType.Id))) ||
                ExcludedByFilters(events))
            {
                continue;
            }

            candidates.Add(batch with { Events = events });
        }

        return candidates;
    }

    /// <summary>
    /// Gets whether the subscription's filters leave out every one of the events, the same way <see cref="HandleEventsForPartition"/>
    /// skips a partition without delivering it.
    /// </summary>
    /// <param name="events">The events of one partition.</param>
    /// <returns>True if the filters exclude all of them; otherwise false.</returns>
    bool ExcludedByFilters(IReadOnlyCollection<AppendedEvent> events)
    {
        if (_subscription.Filters is not { } filters)
        {
            return false;
        }

        return (filters.EventSourceType is { } eventSourceType && eventSourceType != EventSourceType.Unspecified && !events.Any(_ => _.Context.EventSourceType == eventSourceType)) ||
            (filters.EventStreamType is { } eventStreamType && !eventStreamType.IsAll && !events.Any(_ => _.Context.EventStreamType == eventStreamType)) ||
            (filters.Tags.Any() && !events.Any(_ => _.Context.Tags.Any(t => filters.Tags.Contains(t.Value))));
    }

    sealed record PrefetchedDelivery(ObserverSubscriberResult? Result, Exception? Failure, DeliveryFenceContext? Fence, IReadOnlyList<AppendedEvent> Events);

    sealed class PageSettlement
    {
        public Dictionary<Key, EventSequenceNumber> Pending { get; } = [];

        public EventSequenceNumber? LastStoredNext { get; set; }
    }
}
