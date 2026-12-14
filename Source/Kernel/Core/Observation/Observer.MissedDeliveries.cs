// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly Dictionary<Key, EventSequenceNumber> _missedDeliveries = new();
    readonly Dictionary<Key, (EventSequenceNumber First, EventSequenceNumber Last)> _heldBackDeliveries = new();
    readonly HashSet<Key> _repairingMissedDeliveries = [];

    // The range the last accepted observer-wide catch-up round proved it read: every partition from From through Through.
    (EventSequenceNumber From, EventSequenceNumber Through)? _lastCatchUpCoverage;

    /// <inheritdoc/>
    public async Task LiveDeliveriesDiscarded(IReadOnlyList<DiscardedLiveDelivery> discarded)
    {
        if (IsRetired || _removed) return;
        foreach (var delivery in discarded.Where(_ => _.First.IsActualValue))
        {
            // The queue does not await this notice, so it can arrive after the spill's own catch-up round already read the range.
            // Rewinding then would start a second reader for events that round delivered.
            if (_lastCatchUpCoverage is { } coverage && coverage.From <= delivery.First && coverage.Through >= delivery.Last) continue;

            // Hold the cursor at or before the range before anything is awaited: another partition's catch-up reporting a
            // later event must not move the cursor past events that never reached this observer.
            _heldBackDeliveries[delivery.Partition] = _heldBackDeliveries.TryGetValue(delivery.Partition, out var existing)
                ? (existing.First < delivery.First ? existing.First : delivery.First, existing.Last > delivery.Last ? existing.Last : delivery.Last)
                : (delivery.First, delivery.Last);
            if (delivery.First < State.NextEventSequenceNumber)
            {
                State = State with { NextEventSequenceNumber = delivery.First };
            }

            QueueMissedDelivery(delivery.Partition, delivery.First);
        }

        await RepairMissedDeliveries();
    }

    EventSequenceNumber CursorBeforePending(Key partition, EventSequenceNumber candidate, EventSequenceNumber? previous = null)
    {
        var before = previous ?? State.NextEventSequenceNumber;
        if (candidate <= before) return candidate;
        var outstanding = _heldBackDeliveries.Where(_ => _.Key != partition).Select(_ => _.Value.First);
        foreach (var pending in outstanding.Where(_ => _.IsActualValue && _ >= before))
        {
            if (pending < candidate) candidate = pending;
        }

        // Failed partitions retain their own recovery position. Only missed-delivery repair deliberately
        // rewinds the observer-wide position, including held-back bounds already behind the previous cursor.
        return candidate;
    }

    bool PartitionHasPendingWork(Key partition) => Failures.IsFailed(partition) ||
        State.CatchingUpPartitions.Contains(partition) || State.ReplayingPartitions.Contains(partition);

    void RememberHeldBackDeliveries(Key partition, IEnumerable<AppendedEvent> events)
    {
        // Legacy replay handover has its own persisted held-back position and is intentionally unchanged.
        if (HeldBackReasonFor(partition) is not { } reason || reason == SuspectedSkipReason.HeldBackWhileReplaying) return;
        foreach (var sequence in events.Where(_ => IsOfInterest(_subscription, State.SubscribesToAllEvents, _)).Select(_ => _.Context.SequenceNumber))
        {
            var range = _heldBackDeliveries.GetValueOrDefault(partition, (First: sequence, Last: sequence));
            _heldBackDeliveries[partition] = (sequence < range.First ? sequence : range.First, sequence > range.Last ? sequence : range.Last);
        }
    }

    void CompleteHeldBackDelivery(Key partition, EventSequenceNumber through)
    {
        if (!through.IsActualValue) return;
        if (_missedDeliveries.TryGetValue(partition, out var missed) && missed <= through) _missedDeliveries.Remove(partition);
        if (!_heldBackDeliveries.TryGetValue(partition, out var range) || through < range.First) return;
        if (through >= range.Last)
        {
            _heldBackDeliveries.Remove(partition);
        }
        else
        {
            // A conservative lower bound is sufficient: the catch-up reader selects applicable events.
            _heldBackDeliveries[partition] = (through.Next(), range.Last);
        }
    }

    void QueueMissedDelivery(Key partition, EventSequenceNumber first)
    {
        if (!_missedDeliveries.TryGetValue(partition, out var pending) || first < pending)
        {
            _missedDeliveries[partition] = first;
        }
    }

    void QueueSuspectedSkip(Key partition, EventSequenceNumber first, int count, SuspectedSkipReason reason)
    {
        QueueMissedDelivery(partition, first);
        ReportSuspectedSkip(partition, first, count, reason);
    }

    async Task<bool> RepairDiscardedDeliveries(Key partition, IEnumerable<AppendedEvent> events, EventSequenceNumber next)
    {
        NoteDiscardedEvents(partition, events, next);
        if (!_missedDeliveries.ContainsKey(partition)) return false;
        await RepairMissedDeliveries();
        return true;
    }

    void QueueUnownedHeldBackDeliveries()
    {
        foreach (var (partition, range) in _heldBackDeliveries.Where(_ => !PartitionHasPendingWork(_.Key)))
        {
            QueueMissedDelivery(partition, range.First);
        }
    }

    bool MissedDeliveryAlreadyOwned(Key partition)
    {
        if (!PartitionHasPendingWork(partition)) return false;
        _missedDeliveries.Remove(partition);
        return true;
    }

    async Task RepairMissedDeliveries()
    {
        if (!_isPreparingCatchup) QueueUnownedHeldBackDeliveries();
        foreach (var (partition, first) in _missedDeliveries.OrderBy(_ => _.Value).ToArray())
        {
            if (!CanRepairMissedDeliveries()) return;

            // The snapshot is stale once something was awaited: another repair may have taken the partition on meanwhile.
            if (!_missedDeliveries.ContainsKey(partition) || _repairingMissedDeliveries.Contains(partition)) continue;

            // An observer-wide catch-up being prepared reads this range itself; a partition job started now would deliver it twice (#6809).
            // The entry stays, so it is repaired once preparation ends if the catch-up did not take the partition on. The rewind is
            // persisted first: if the catch-up fails and the silo restarts, recovery must not resume beyond the undelivered range.
            if (_isPreparingCatchup && !_preparingCatchUpHandedOver && (_preparingCatchUpFrom is not { } from || first >= from))
            {
                await WriteStateAsync();
                continue;
            }

            if (State.InFlightPartitions.Contains(partition) || MissedDeliveryAlreadyOwned(partition)) continue;

            // Reserved before anything is awaited, so exactly one path owns the partition's repair.
            _repairingMissedDeliveries.Add(partition);
            try
            {
                await RepairMissedDelivery(partition, first);
            }
            finally
            {
                _repairingMissedDeliveries.Remove(partition);
            }
        }
    }

    bool CanRepairMissedDeliveries() => IsObserverLive() && IsActiveAndNotQuarantined() && _subscription.IsSubscribed && !CannotWriteState();

    async Task RepairMissedDelivery(Key partition, EventSequenceNumber first)
    {
        // Persist the rewind before starting a job. Even if starting it fails or activation ends here,
        // reconnect cannot resume beyond the acknowledged event that has not been delivered.
        if (first < State.NextEventSequenceNumber)
        {
            State = State with { NextEventSequenceNumber = first };
        }

        // Always write, even when a previous suspended attempt already changed the in-memory position.
        await WriteStateAsync();
        if (!CanRepairMissedDeliveries()) return;

        try
        {
            await StartCatchupJob(partition, first);
        }
        catch (Exception exception)
        {
            State.CatchingUpPartitions.Remove(partition);
            _partitionHoldsVersion++;
            await PartitionFailed(partition, first, [exception.Message], exception.StackTrace ?? string.Empty);
        }

        _missedDeliveries.Remove(partition);
    }
}
