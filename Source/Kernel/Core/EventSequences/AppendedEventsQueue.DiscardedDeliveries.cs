// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.EventSequences;

/// <content>
/// Reports deliveries lost when a live observer lane closes.
/// </content>
public partial class AppendedEventsQueue
{
    void LaneDiscarded(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events) => ReportLaneDiscard(lane, events, checkPartitionJobAdvance: false);

    void ReportDiscardedOnLeave(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events)
    {
        // Decided when sent, not when the observer left: the lane reports only after its delivery in flight has settled,
        // and a silo below the held-back delivery floor that joined meanwhile would take the notice for a spill and may
        // replay an event already recovered.
        if (!HeldBackDeliveryFloor.IsReached(_clusterReleases))
        {
            return;
        }

        ReportLaneDiscard(lane, events, checkPartitionJobAdvance: true);
    }

    void ReportLaneDiscard(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events, bool checkPartitionJobAdvance)
    {
        if (_isDisposed || _isResetting)
        {
            return;
        }

        _ = NotifyDiscardedLiveDeliveries(lane.Observer, lane.ObserverKey, events, checkPartitionJobAdvance);
    }

    async Task NotifyDiscardedLiveDeliveries(IObserver observer, ObserverKey observerKey, IReadOnlyList<AppendedEvent> events, bool checkPartitionJobAdvance = false)
    {
        try
        {
            var discarded = events
                .GroupBy(_ => _.Context.EventSourceId)
                .Select(group => new DiscardedLiveDelivery(group.Key, group.Min(_ => _.Context.SequenceNumber)!, group.Max(_ => _.Context.SequenceNumber)!)
                {
                    CheckPartitionJobAdvanceFor = checkPartitionJobAdvance ? group.Select(_ => _.Context.SequenceNumber).ToArray() : null
                })
                .ToArray();
            await observer.LiveDeliveriesDiscarded(discarded);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Catch-up still reads from the persisted cursor, but cannot repair a discarded position the cursor already passed.
            Observe(() => _logger.DiscardedLiveDeliveriesNotNotified(observerKey, ex));
        }
    }
}
