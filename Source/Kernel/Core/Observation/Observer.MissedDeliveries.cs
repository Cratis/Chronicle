// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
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
    /// Counts changes to the held-back ledger, and the count the last confirmed state save carried, so a clear whose save failed stays pending.
    /// </summary>
    long _heldBackLedgerVersion;
    long _heldBackLedgerPersistedVersion;

    /// <summary>
    /// A transition hook can return a State from before the held-back list was first written.
    /// </summary>
    bool _heldBackPersistenceStarted;

    /// <summary>
    /// What the last accepted observer-wide catch-up round proved it read.
    /// </summary>
    CatchUpCoverage? _lastCatchUpCoverage;

    /// <summary>
    /// Gets whether to persist the held-back ledger. The release check only controls starting persistence.
    /// </summary>
    bool HeldBackPersistenceAllowed => _heldBackPersistenceStarted || State.HeldBackDeliveries is not null || HeldBackDeliveryFloor.IsReached(clusterReleases);

    bool HeldBackLedgerNeedsPersistence => HeldBackPersistenceAllowed && _heldBackLedgerVersion != _heldBackLedgerPersistedVersion;

    /// <inheritdoc/>
    public async Task LiveDeliveriesDiscarded(IReadOnlyList<DiscardedLiveDelivery> discarded)
    {
        if (IsRetired || _removed) return;
        var stored = false;
        foreach (var delivery in discarded.Where(_ => _.First.IsActualValue))
        {
            // The queue does not await this notice, so it can arrive after the spill's own catch-up round already read the range.
            // Rewinding then would start a second reader for events that round delivered.
            if (_lastCatchUpCoverage?.Reads(delivery) == true) continue;

            // At or beyond the cursor, the observer-wide catch-up that follows every spill reads the range itself; a partition job
            // as well would deliver it twice. Only a range the cursor already passed needs a repair of its own, or one of a failed
            // partition that the catch-up leaves out and whose retry starts later.
            if (delivery.First >= State.NextEventSequenceNumber && !IsLeftToALaterRetry(delivery)) continue;

            // Repaired per partition: the observer-wide cursor is neither rewound nor held back, or the observer-wide catch-up
            // would read through partitions already delivered live and deliver them twice (#6809). The partition job's claim is
            // persisted when it starts, which is what keeps the repair across a restart.
            ForgetPartitionProgress(delivery.Partition);
            _discardNoticeFirsts[delivery.Partition] = _discardNoticeFirsts.TryGetValue(delivery.Partition, out var noticed) && noticed < delivery.First
                ? noticed
                : delivery.First;
            QueueMissedDelivery(delivery.Partition, delivery.First);
            stored |= HoldBackDiscardedDelivery(delivery);
        }

        // Stored before the repair starts, and once for the whole notice: a catch-up or a retry that began after the event may hold the
        // partition for a while, and an activation that ends meanwhile would otherwise take the only record of the event with it (#7336).
        if (stored && !CannotWriteState()) await WriteStateAsync();
        await RepairMissedDeliveries();
    }

    /// <summary>
    /// Adds a discarded delivery to what is stored as held back for its partition, which is one range however often it is reported.
    /// </summary>
    /// <param name="delivery">The discarded delivery.</param>
    /// <returns>True if that changed what is to be stored.</returns>
    bool HoldBackDiscardedDelivery(DiscardedLiveDelivery delivery)
    {
        if (!HeldBackPersistenceAllowed) return false;
        var held = _heldBackDeliveries.TryGetValue(delivery.Partition, out var before);
        var first = held && before.First < delivery.First ? before.First : delivery.First;
        var last = held && before.Last > delivery.Last ? before.Last : delivery.Last;
        if (held && before == (first, last)) return false;
        _heldBackDeliveries[delivery.Partition] = (first, last);
        _heldBackLedgerVersion++;
        return true;
    }

    /// <summary>
    /// Gets whether the retry of the failed partition of a discarded delivery starts after it.
    /// </summary>
    /// <param name="delivery">The discarded delivery.</param>
    /// <returns>True if it does. Nothing is then known to read it: an observer-wide catch-up leaves failed partitions out.</returns>
    bool IsLeftToALaterRetry(DiscardedLiveDelivery delivery) =>
        Failures.IsFailed(delivery.Partition) && !RetryReadsFrom(delivery.Partition, delivery.First);

    EventSequenceNumber CursorBeforePending(Key partition, EventSequenceNumber candidate, EventSequenceNumber? previous = null)
    {
        var before = previous ?? State.NextEventSequenceNumber;
        if (candidate <= before) return candidate;
        if (IsCheckingTerminalCatchUp) return before;

        // The retry of a failed partition reads what is held back from its start, so it does not limit the other partitions. The range
        // stays in the ledger for when the failure is cleared without a retry; unless the ledger is persisted, only the cursor remembers it.
        var outstanding = _heldBackDeliveries
            .Where(_ => _.Key != partition && !(HeldBackPersistenceAllowed && RetryReadsFrom(_.Key, _.Value.First)))
            .Select(_ => _.Value.First);
        foreach (var pending in outstanding.Where(_ => _.IsActualValue && _ >= before))
        {
            if (pending < candidate) candidate = pending;
        }

        // Failed partitions retain their own recovery position. Only missed-delivery repair deliberately
        // rewinds the observer-wide position, including held-back bounds already behind the previous cursor.
        return candidate;
    }

    bool PartitionHasPendingWork(Key partition, bool ignoreCatchUpHold = false) => Failures.IsFailed(partition) ||
        (!ignoreCatchUpHold && IsHeldByCatchUp(partition)) || State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition);

    Storage.Observation.HeldBackPartition[]? HeldBackSnapshot()
    {
        if (!HeldBackPersistenceAllowed) return null;
        _heldBackPersistenceStarted = true;
        return _heldBackDeliveries.Select(_ => new Storage.Observation.HeldBackPartition(_.Key, _.Value.First, _.Value.Last)).ToArray();
    }

    void SeedHeldBackDeliveries()
    {
        if (State.HeldBackDeliveries is not { } stored) return;
        _heldBackPersistenceStarted = true;
        foreach (var held in stored)
        {
            _heldBackDeliveries[held.Partition] = (held.First, held.Last);
        }
    }

    /// <summary>
    /// Treats a stored range behind the cursor as a discarded delivery again, unless the work that owns its partition reads it.
    /// </summary>
    /// <remarks>
    /// Where a read of the previous activation started is only known from the claim or the failure it belongs to. When neither says
    /// that the range was read, it is read once more, because an event may be handled twice but not lost (#7336).
    /// </remarks>
    void SeedDiscardedDeliveries()
    {
        foreach (var (partition, range) in _heldBackDeliveries.Where(_ => _.Value.First < State.NextEventSequenceNumber))
        {
            if (RetryReadsFrom(partition, range.First)) continue;
            if (PartitionCatchUpClaim(State, partition) is { ResumePosition.IsActualValue: true } claim && claim.ResumePosition <= range.First) continue;
            _discardNoticeFirsts[partition] = range.First;

            // A partition without other work is queued by the first repair. The start of a retry is only moved for a queued one.
            if (Failures.IsFailed(partition)) QueueMissedDelivery(partition, range.First);
        }
    }

    bool RememberHeldBackDeliveries(Key partition, IEnumerable<AppendedEvent> events)
    {
        // Legacy replay handover has its own persisted held-back position and is intentionally unchanged.
        if (HeldBackReasonFor(partition) is not { } reason || reason == SuspectedSkipReason.HeldBackWhileReplaying) return false;
        var before = _heldBackDeliveries.GetValueOrDefault(partition);
        foreach (var sequence in events.Where(_ => IsOfInterest(_subscription, State.SubscribesToAllEvents, _)).Select(_ => _.Context.SequenceNumber))
        {
            var range = _heldBackDeliveries.GetValueOrDefault(partition, (First: sequence, Last: sequence));
            _heldBackDeliveries[partition] = (sequence < range.First ? sequence : range.First, sequence > range.Last ? sequence : range.Last);
        }

        return _heldBackDeliveries.TryGetValue(partition, out var after) && after != before;
    }

    bool CompleteHeldBackDelivery(Key partition, EventSequenceNumber through)
    {
        if (!through.IsActualValue) return false;

        // A report does not say where its reader started, so it never clears a discarded event: an outdated retry may have started after it.
        if (_missedDeliveries.TryGetValue(partition, out var missed) && missed <= through && !IsDiscarded(partition, missed)) _missedDeliveries.Remove(partition);
        if (_discardNoticeFirsts.TryGetValue(partition, out var noticed) && noticed <= through) return false;
        if (!_heldBackDeliveries.TryGetValue(partition, out var range) || through < range.First) return false;
        if (through >= range.Last)
        {
            _heldBackDeliveries.Remove(partition);
        }
        else
        {
            // A conservative lower bound is sufficient: the catch-up reader selects applicable events.
            _heldBackDeliveries[partition] = (through.Next(), range.Last);
        }

        _heldBackLedgerVersion++;
        return true;
    }

    /// <summary>
    /// Gets whether a queued repair of a partition starts at or before an event whose discard was reported.
    /// </summary>
    /// <param name="partition">The partition the repair is for.</param>
    /// <param name="first">Where the repair starts.</param>
    /// <returns>True if it does. Only a read known to have started at or before the event settles it.</returns>
    bool IsDiscarded(Key partition, EventSequenceNumber first) => _discardNoticeFirsts.TryGetValue(partition, out var noticed) && first <= noticed;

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
        SettleDiscardNotice(partition, from, range.Last);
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

    /// <summary>
    /// Gets whether the retry of a failed partition reads its events from a position, so the observer-wide cursor can move past them.
    /// </summary>
    /// <param name="partition">The partition the events belong to.</param>
    /// <param name="first">The first event not delivered yet.</param>
    /// <returns>True if the partition has failed and its retry starts at or before the event.</returns>
    bool RetryReadsFrom(Key partition, EventSequenceNumber first) =>
        Failures.TryGet(partition, out var failure) && RetryStartOf(failure) is { IsActualValue: true } start && first >= start;

    /// <summary>
    /// Queues what is held back for the failed partitions, for when their failures are cleared without the retry that would have read it.
    /// </summary>
    /// <remarks>
    /// The cursor may have moved past these events while the retry owned them. It is moved back in the same write that precedes the
    /// removal of the failures, so a restart or a catch-up that starts before the repair reads them as well.
    /// </remarks>
    void QueueHeldBackDeliveriesOfFailedPartitions()
    {
        foreach (var (partition, range) in _heldBackDeliveries.Where(_ => Failures.IsFailed(_.Key)))
        {
            QueueMissedDelivery(partition, range.First);
            RewindCursorTo(range.First);
        }
    }

    void QueueUnownedHeldBackDeliveries()
    {
        foreach (var (partition, range) in _heldBackDeliveries.Where(_ => !PartitionHasPendingWork(_.Key)))
        {
            QueueMissedDelivery(partition, range.First);
        }
    }

    /// <summary>
    /// Moves the retry of each failed partition back to the discarded event it would otherwise start after.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Nothing else delivers the event: a catch-up of the observer leaves failed partitions out, and so does live delivery. An event
    /// whose earlier start could not be stored stays queued, and is tried again by the next repair.
    /// </remarks>
    async Task RetryFailedPartitionsFromDiscardedDeliveries()
    {
        foreach (var partition in _discardNoticeFirsts.Keys.ToArray())
        {
            if (CannotWriteState()) return;
            if (TryGetDiscardBeforeRetry(partition, out _, out _)) await RetryFromDiscardedDelivery(partition);
        }
    }

    /// <summary>
    /// Finds the discarded event of a failed partition that is before the start of its retry.
    /// </summary>
    /// <param name="partition">The partition the event belongs to.</param>
    /// <param name="failure">The failure of the partition.</param>
    /// <param name="first">The first event not delivered yet.</param>
    /// <returns>True if there is such an event. A lost catch-up is left out: only a replay recovers it, and that reads every event.</returns>
    bool TryGetDiscardBeforeRetry(Key partition, [NotNullWhen(true)] out FailedPartition? failure, [NotNullWhen(true)] out EventSequenceNumber? first)
    {
        failure = null;
        return _missedDeliveries.TryGetValue(partition, out first) &&
            _discardNoticeFirsts.TryGetValue(partition, out var noticed) && first <= noticed &&
            Failures.TryGet(partition, out failure) && !HasLostItsCatchUp(failure) && !RetryReadsFrom(partition, first);
    }

    async Task RetryFromDiscardedDelivery(Key partition)
    {
        await _alertMutationLock.WaitAsync();
        try
        {
            if (IsRetired || _removed || !TryGetDiscardBeforeRetry(partition, out var failure, out var first)) return;

            // The new token makes a retry that already runs outdated: it did not read the event, so it must not clear the failure.
            WarnAboutLegacyRetryStart(failure);
            var previous = failure.RetryStart;
            failure.RetryStart = new(first, Guid.NewGuid());
            var stored = false;
            try
            {
                if (CanScheduleFailedPartitionRetries() && CanBeRetried(failure)) await EnsureFailedPartitionRetryWakeup(failure);
                stored = await WriteFailedPartitions();
            }
            catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
            {
                logger.RetryFromDiscardedDeliveryNotStored(partition, first, exception.GetType().Name);
            }
            finally
            {
                if (!stored) failure.RetryStart = previous;
            }

            if (!stored) return;
            logger.RetryingFromDiscardedDelivery(partition, first);

            // An earlier event may have been reported during the write, and the stored start does not cover it.
            if (_missedDeliveries.TryGetValue(partition, out var pending) && pending < first) return;
            ForgetDiscardNotice(partition);
            _missedDeliveries.Remove(partition);
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    bool MissedDeliveryAlreadyOwned(Key partition)
    {
        if (!PartitionHasPendingWork(partition)) return false;

        // The retry of the partition starts after this event, so nothing owns it until that start is moved back.
        if (TryGetDiscardBeforeRetry(partition, out _, out _)) return true;

        // The catch-up that holds the partition may have started after this event, or have left the partition out. The event stays queued
        // until that catch-up is known to have read it, and is repaired once the partition is released otherwise.
        if (_missedDeliveries.TryGetValue(partition, out var first) && IsDiscarded(partition, first) && !IsOwnedByRetryOrReplay(partition)) return true;
        _missedDeliveries.Remove(partition);
        return true;
    }

    /// <summary>
    /// Gets whether a retry or a replay owns a partition, rather than a catch-up.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <returns>True if one does. A partition whose catch-up was lost is recovered by a replay as well.</returns>
    bool IsOwnedByRetryOrReplay(Key partition) =>
        Failures.IsFailed(partition) || State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition);

    async Task RepairMissedDeliveries()
    {
        // Before the check for a concluded catch-up: this only moves the retry of a failed partition, which no catch-up owns.
        if (_discardNoticeFirsts.Count > 0) await RetryFailedPartitionsFromDiscardedDeliveries();
        if (IsCheckingTerminalCatchUp) return;
        if (_resumingFromDormancy)
        {
            await RewindInterruptedDormantResume();
            return;
        }

        if (!_isPreparingCatchup) QueueUnownedHeldBackDeliveries();
        if (_discardNoticeFirsts.Count > 0 && !CanRepairMissedDeliveries())
        {
            // A notice that cannot be repaired now has nothing durable but the cursor: hold it at the discarded range, so a restart reads it.
            // The retry of a failed partition reads its own events, so holding the cursor for them would only repeat the other partitions' events.
            foreach (var noticed in _discardNoticeFirsts.Where(_ => !RetryReadsFrom(_.Key, _.Value)).Select(_ => _.Value)) RewindCursorTo(noticed);
            if (!CannotWriteState()) await WriteStateAsync();
            return;
        }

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
                if (RetryReadsFrom(partition, first)) continue;
                RewindCursorTo(first);
                await WriteStateAsync();
                continue;
            }

            if (State.InFlightPartitions.Contains(partition) || HasCatchUpSkip(partition) || MissedDeliveryAlreadyOwned(partition)) continue;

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
        // A discard notice whose partition job starts in this call does not rewind the observer-wide cursor (the job's claim is
        // persisted when it starts). Whatever cannot start now keeps the durable lower bound instead: reconnect or a restart
        // must not resume beyond the acknowledged event that has not been delivered.
        var fromDiscardNotice = _discardNoticeFirsts.TryGetValue(partition, out var noticeFirst) && noticeFirst == first;
        if (!fromDiscardNotice || !CanRepairMissedDeliveries())
        {
            RewindCursorTo(first);
        }

        // Always write, even when a previous suspended attempt already changed the in-memory position.
        await WriteStateAsync();
        if (!CanRepairMissedDeliveries())
        {
            if (fromDiscardNotice)
            {
                RewindCursorTo(first);
                await WriteStateAsync();
            }

            return;
        }

        try
        {
            await StartCatchupJob(partition, first);
        }
        catch (Exception exception)
        {
            ReleaseCatchUpHold(partition);
            await PartitionFailed(partition, first, [exception.Message], exception.StackTrace ?? string.Empty);
            await DrainCatchUpPartitionReplay(partition, first);
        }

        ForgetDiscardNotice(partition);
        _missedDeliveries.Remove(partition);
    }

    void ForgetDiscardNotice(Key partition)
    {
        _discardNoticeFirsts.Remove(partition);
    }

    /// <summary>
    /// Forgets the discard notice of a partition once a read that is known to have started at or before it has passed it.
    /// </summary>
    /// <param name="partition">The partition that was read.</param>
    /// <param name="start">Where the read started; null when that is not known, and the notice then stays.</param>
    /// <param name="through">The last event the read passed.</param>
    void SettleDiscardNotice(Key partition, EventSequenceNumber? start, EventSequenceNumber through)
    {
        if (start?.IsActualValue != true || !through.IsActualValue ||
            !_discardNoticeFirsts.TryGetValue(partition, out var noticed) || start > noticed || noticed > through)
        {
            return;
        }

        if (_missedDeliveries.TryGetValue(partition, out var missed) && missed <= noticed && start <= missed) _missedDeliveries.Remove(partition);
        ForgetDiscardNotice(partition);
        if (_heldBackDeliveries.TryGetValue(partition, out var range) && start <= range.First) CompleteHeldBackDelivery(partition, through);
    }

    /// <summary>
    /// Forgets the discard notices that a completed observer-wide catch-up read.
    /// </summary>
    /// <param name="coverage">What the catch-up read.</param>
    void SettleDiscardNotices(CatchUpCoverage coverage)
    {
        foreach (var partition in _discardNoticeFirsts.Keys.Where(_ => !coverage.LeftOut.Contains(_)).ToArray())
        {
            SettleDiscardNotice(partition, coverage.From, coverage.Through);
        }
    }

    /// <summary>
    /// Forgets what is held back for the partitions a replay of the whole observer read, as far as it read each of them.
    /// </summary>
    /// <param name="replayedPartitions">The partitions the replay handled successfully from their first event, and how far.</param>
    void ForgetHeldBackDeliveriesCoveredByReplay(IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions)
    {
        foreach (var partition in _heldBackDeliveries.Keys.Union(_discardNoticeFirsts.Keys).ToArray())
        {
            if (!replayedPartitions.TryGetValue(partition, out var through)) continue;
            SettleDiscardNotice(partition, EventSequenceNumber.First, through);
            CompleteHeldBackDelivery(partition, through);
        }
    }

    void RewindCursorTo(EventSequenceNumber first)
    {
        if (first < State.NextEventSequenceNumber)
        {
            ForgetPartitionProgress();
            State = State with { NextEventSequenceNumber = first };
        }
    }

    /// <summary>
    /// The range an observer-wide catch-up read, and the partitions it left out.
    /// </summary>
    sealed record CatchUpCoverage(EventSequenceNumber From, EventSequenceNumber Through, IReadOnlySet<Key> LeftOut)
    {
        public bool Reads(DiscardedLiveDelivery delivery) => From <= delivery.First && Through >= delivery.Last && !LeftOut.Contains(delivery.Partition);
    }
}
