// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly Dictionary<Key, EventSequenceNumber> _missedDeliveries = new();
    readonly Dictionary<Key, (EventSequenceNumber First, EventSequenceNumber Last)> _heldBackDeliveries = new();
    readonly HashSet<Key> _repairingMissedDeliveries = [];

    /// <summary>
    /// First sequence number per partition of a discard notice not yet repaired; repairing these never rewinds the observer-wide cursor.
    /// </summary>
    readonly Dictionary<Key, EventSequenceNumber> _discardNoticeFirsts = new();

    /// <summary>
    /// Tracks transferred skip ranges: true for skip-only work, false for a mix with ordinary held-back work.
    /// The distinction is not persisted; after reactivation, repair uses the ordinary rewind.
    /// </summary>
    readonly Dictionary<Key, bool> _catchUpSkipRanges = [];

    /// <summary>
    /// Counts changes to the held-back ledger, and the count the last confirmed state save carried, so a clear whose save failed stays pending.
    /// </summary>
    long _heldBackLedgerVersion;
    long _heldBackLedgerPersistedVersion;

    /// <summary>
    /// The range the last accepted observer-wide catch-up round proved it read: every partition from From through Through.
    /// </summary>
    (EventSequenceNumber From, EventSequenceNumber Through, HashSet<Key> ExcludedPartitions)? _lastCatchUpCoverage;

    /// <summary>
    /// Gets whether the held-back ledger is persisted; a mixed-release cluster keeps today's memory-only ledger (#4583).
    /// </summary>
    bool HeldBackPersistenceAllowed => HeldBackDeliveryFloor.IsReached(clusterReleases);

    bool HeldBackLedgerNeedsPersistence => HeldBackPersistenceAllowed && _heldBackLedgerVersion != _heldBackLedgerPersistedVersion;

    /// <inheritdoc/>
    public async Task LiveDeliveriesDiscarded(IReadOnlyList<DiscardedLiveDelivery> discarded)
    {
        if (IsRetired || _removed) return;
        foreach (var delivery in discarded.Where(_ => _.First.IsActualValue))
        {
            // The queue does not await this notice, so it can arrive after the spill's own catch-up round already read the range.
            // Rewinding then would start a second reader for events that round delivered.
            if (_lastCatchUpCoverage is { } coverage && coverage.From <= delivery.First && coverage.Through >= delivery.Last &&
                !coverage.ExcludedPartitions.Contains(delivery.Partition))
            {
                continue;
            }

            // At or beyond the cursor, the observer-wide catch-up that follows every spill reads the range itself; a partition job
            // as well would deliver it twice. Only a range the cursor already passed needs a repair of its own.
            if (delivery.First >= State.NextEventSequenceNumber) continue;

            // Repaired per partition: the observer-wide cursor is neither rewound nor held back, or the observer-wide catch-up
            // would read through partitions already delivered live and deliver them twice (#6809). The partition job's claim is
            // persisted when it starts, which is what keeps the repair across a restart.
            _discardNoticeFirsts[delivery.Partition] = _discardNoticeFirsts.TryGetValue(delivery.Partition, out var noticed) && noticed < delivery.First
                ? noticed
                : delivery.First;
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
        IsHeldByCatchUp(partition) || State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition);

    Storage.Observation.HeldBackPartition[]? HeldBackSnapshot() => !HeldBackPersistenceAllowed ? null : _heldBackDeliveries.Select(_ => new Storage.Observation.HeldBackPartition(_.Key, _.Value.First, _.Value.Last)).ToArray();

    void SeedHeldBackDeliveries()
    {
        if (!HeldBackPersistenceAllowed) return;
        foreach (var held in State.HeldBackDeliveries ?? [])
        {
            _heldBackDeliveries[held.Partition] = (held.First, held.Last);
        }
    }

    bool RememberHeldBackDeliveries(Key partition, IEnumerable<AppendedEvent> events)
    {
        // Legacy replay handover has its own persisted held-back position and is intentionally unchanged.
        if (HeldBackReasonFor(partition) is not { } reason || reason == SuspectedSkipReason.HeldBackWhileReplaying) return false;
        var before = _heldBackDeliveries.GetValueOrDefault(partition);
        foreach (var sequence in events.Where(_ => IsOfInterest(_subscription, State.SubscribesToAllEvents, _)).Select(_ => _.Context.SequenceNumber))
        {
            if (IsHeldByCatchUp(partition)) MarkOrdinaryHeldBackDelivery(partition);
            var range = _heldBackDeliveries.GetValueOrDefault(partition, (First: sequence, Last: sequence));
            _heldBackDeliveries[partition] = (sequence < range.First ? sequence : range.First, sequence > range.Last ? sequence : range.Last);
        }

        return _heldBackDeliveries.TryGetValue(partition, out var after) && after != before;
    }

    bool CompleteHeldBackDelivery(Key partition, EventSequenceNumber through)
    {
        if (!through.IsActualValue) return false;
        if (_missedDeliveries.TryGetValue(partition, out var missed) && missed <= through) _missedDeliveries.Remove(partition);
        if (!_heldBackDeliveries.TryGetValue(partition, out var range) || through < range.First) return false;
        if (through >= range.Last)
        {
            _heldBackDeliveries.Remove(partition);
            _catchUpSkipRanges.Remove(partition);
        }
        else
        {
            // A conservative lower bound is sufficient: the catch-up reader selects applicable events.
            _heldBackDeliveries[partition] = (through.Next(), range.Last);
        }

        _heldBackLedgerVersion++;
        return true;
    }

    (EventSequenceNumber First, EventSequenceNumber Last)? HeldBackRangeFrom(Key partition, EventSequenceNumber from) =>
        _heldBackDeliveries.TryGetValue(partition, out var range) && range.First >= from ? range : null;

    /// <summary>
    /// Stops holding back a range that storage says has nothing left to deliver, as when its events were redacted meanwhile.
    /// </summary>
    /// <param name="partition">The partition the range is held back for.</param>
    /// <param name="from">The position storage was asked from.</param>
    /// <param name="heldBack">The range as it was before storage was asked; null when none was held back.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Kept, the range would be repaired by a catch-up that reads nothing and leaves it in place, without end. Storage only
    /// answered for the range it was asked about: an event held back while it was looking stays held back.
    /// </remarks>
    async Task ForgetUndeliverableHeldBackRange(Key partition, EventSequenceNumber from, (EventSequenceNumber First, EventSequenceNumber Last)? heldBack)
    {
        if (heldBack is not { } range || !_heldBackDeliveries.TryGetValue(partition, out var current) || current.First != range.First) return;
        var queued = _missedDeliveries.GetValueOrDefault(partition, from);
        CompleteHeldBackDelivery(partition, range.Last);

        // Storage was not asked about anything before the position it was asked from.
        if (queued < from) QueueMissedDelivery(partition, queued);
        if (!CannotWriteState()) await WriteStateAsync();
    }

    void QueueMissedDelivery(Key partition, EventSequenceNumber first)
    {
        if (!_missedDeliveries.TryGetValue(partition, out var pending) || first < pending)
        {
            _missedDeliveries[partition] = first;
        }
    }

    bool HasCatchUpSkipRangeBehindCursor(Key partition) => IsOnlyCatchUpSkipRange(partition) &&
        _heldBackDeliveries.TryGetValue(partition, out var held) && held.First < State.NextEventSequenceNumber;

    bool IsOnlyCatchUpSkipRange(Key partition) => _catchUpSkipRanges.GetValueOrDefault(partition);

    void MarkOrdinaryHeldBackDelivery(Key partition)
    {
        if (_catchUpSkipRanges.ContainsKey(partition)) _catchUpSkipRanges[partition] = false;
    }

    void QueueHeldBackRange(Key partition, EventSequenceNumber first, EventSequenceNumber last)
    {
        var hasHeldBackRange = _heldBackDeliveries.TryGetValue(partition, out var range);
        _catchUpSkipRanges.TryAdd(partition, !hasHeldBackRange);
        if (!hasHeldBackRange) range = (first, last);
        var earliest = first < range.First ? first : range.First;
        _heldBackDeliveries[partition] = (earliest, last > range.Last ? last : range.Last);
        _heldBackLedgerVersion++;
        QueueMissedDelivery(partition, earliest);
        if (!HeldBackPersistenceAllowed) RewindCursorTo(earliest);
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
        if (_resumingFromDormancy)
        {
            await RewindInterruptedDormantResume();
            return;
        }

        if (!_isPreparingCatchup) QueueUnownedHeldBackDeliveries();
        if (_discardNoticeFirsts.Count > 0 && !CanRepairMissedDeliveries())
        {
            // A notice that cannot be repaired now has nothing durable but the cursor: hold it at the discarded range, so a restart reads it.
            foreach (var noticed in _discardNoticeFirsts.Values) RewindCursorTo(noticed);
            if (!CannotWriteState()) await WriteStateAsync();
            return;
        }

        if (_catchUpSkipRanges.Count != 0 && (!CanRepairMissedDeliveries() || IsWithoutClient) &&
            HeldBackLedgerNeedsPersistence && !CannotWriteState())
        {
            await WriteStateAsync();
        }

        foreach (var (partition, first) in _missedDeliveries.OrderBy(_ => _.Value).ToArray())
        {
            if (!CanRepairMissedDeliveries()) return;

            // The snapshot is stale once something was awaited: another repair may have taken the partition on meanwhile.
            if (!_missedDeliveries.TryGetValue(partition, out var pending) || _repairingMissedDeliveries.Contains(partition)) continue;
            var fromCatchUpSkip = _catchUpSkipRanges.ContainsKey(partition);
            if (fromCatchUpSkip && IsWithoutClient) continue;
            var repairFrom = fromCatchUpSkip ? pending : first;

            // An observer-wide catch-up being prepared reads this range itself; a partition job started now would deliver it twice (#6809).
            // The entry stays, so it is repaired once preparation ends if the catch-up did not take the partition on. The rewind is
            // persisted first: if the catch-up fails and the silo restarts, recovery must not resume beyond the undelivered range.
            if (_isPreparingCatchup && !_preparingCatchUpHandedOver && (_preparingCatchUpFrom is not { } from || repairFrom >= from))
            {
                RewindCursorTo(repairFrom);
                await WriteStateAsync();
                continue;
            }

            if (State.InFlightPartitions.Contains(partition) || HasCatchUpSkip(partition) || MissedDeliveryAlreadyOwned(partition)) continue;

            // Reserved before anything is awaited, so exactly one path owns the partition's repair.
            _repairingMissedDeliveries.Add(partition);
            try
            {
                await RepairMissedDelivery(partition, repairFrom, fromCatchUpSkip);
            }
            finally
            {
                _repairingMissedDeliveries.Remove(partition);
            }
        }
    }

    bool CanRepairMissedDeliveries() => IsObserverLive() && IsActiveAndNotQuarantined() && _subscription.IsSubscribed && !CannotWriteState();

    async Task RepairMissedDelivery(Key partition, EventSequenceNumber first, bool fromCatchUpSkip)
    {
        // A discard notice whose partition job starts in this call does not rewind the observer-wide cursor (the job's claim is
        // persisted when it starts). Whatever cannot start now keeps the durable lower bound instead: reconnect or a restart
        // must not resume beyond the acknowledged event that has not been delivered.
        var fromDiscardNotice = _discardNoticeFirsts.TryGetValue(partition, out var noticeFirst) && noticeFirst == first;

        // Only an unmixed skip range can rely on the ledger instead of persisting a cursor rewind.
        var skipRangeBehindCursor = HeldBackPersistenceAllowed && HasCatchUpSkipRangeBehindCursor(partition) &&
            _heldBackDeliveries[partition].First <= first && first < State.NextEventSequenceNumber;
        if ((!fromDiscardNotice || !CanRepairMissedDeliveries()) && !skipRangeBehindCursor)
        {
            RewindCursorTo(first);
        }

        // Always write, even when a previous suspended attempt already changed the in-memory position.
        await WriteStateAsync();
        if (!CanRepairMissedDeliveries() || (fromCatchUpSkip && IsWithoutClient))
        {
            if (fromDiscardNotice && !skipRangeBehindCursor)
            {
                RewindCursorTo(first);
                await WriteStateAsync();
            }

            return;
        }

        string? failure = null;
        var stackTrace = string.Empty;
        try
        {
            var started = await TryStartCatchupJob(partition, first);
            if (fromCatchUpSkip && started == PartitionCatchUpStart.Deferred) return;
            if (started == PartitionCatchUpStart.Failed && skipRangeBehindCursor && IsOnlyCatchUpSkipRange(partition))
            {
                failure = "Could not start catch-up for a held-back delivery";
            }
        }
        catch (Exception exception)
        {
            failure = exception.Message;
            stackTrace = exception.StackTrace ?? string.Empty;
        }

        if (failure is not null)
        {
            ReleaseCatchUpHold(partition);
            await PartitionFailed(partition, first, [failure], stackTrace);
            await DrainCatchUpPartitionReplay(partition, first);
        }

        _discardNoticeFirsts.Remove(partition);
        _missedDeliveries.Remove(partition);
    }

    void RewindCursorTo(EventSequenceNumber first)
    {
        if (first < State.NextEventSequenceNumber)
        {
            State = State with { NextEventSequenceNumber = first };
        }
    }
}
