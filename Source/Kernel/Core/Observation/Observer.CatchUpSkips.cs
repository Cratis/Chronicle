// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Helpers;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    CatchUpSkipRound? _catchUpSkipRound;

    CatchUpSkipRound BeginRecordingCatchUpSkips(EventSequenceNumber from)
    {
        AbandonCatchUpSkipRound(_catchUpSkipRound);
        var round = new CatchUpSkipRound(from);
        _catchUpSkipRound = round;
        foreach (var failure in Failures.Partitions)
        {
            round.Skips.TryAdd(failure.Partition, new());
        }

        return round;
    }

    void AbandonCatchUpSkipRound(CatchUpSkipRound? round)
    {
        if (round is null || !ReferenceEquals(round, _catchUpSkipRound)) return;
        _catchUpSkipRound = null;

        // A refused start or registration does not advance the cursor itself. Other partitions can
        // advance it while the job start is in flight, so only forget work the cursor has not passed.
        var next = State.NextEventSequenceNumber;
        if (!next.IsActualValue) return;
        var handedOver = false;
        foreach (var (partition, skip) in round.Skips)
        {
            if (!skip.HandedOut || CatchUpSkipHasOwner(partition)) continue;
            var from = FirstUnsettledEvent(round, skip);
            if (from >= next) continue;

            QueueHeldBackRange(partition, from, next - 1UL);
            handedOver = true;
        }

        if (handedOver) this.ScheduleInSeparateTurn(RepairAbandonedCatchUpSkips);
    }

    async Task RepairAbandonedCatchUpSkips()
    {
        // A mixed-release cluster cannot store the ledger; save the cursor rewind instead.
        if (!HeldBackPersistenceAllowed && !CannotWriteState()) await WriteStateAsync();
        await RepairMissedDeliveries();
    }

    /// <summary>
    /// Forgets skipped events when the observer is taken out of use or the events will be read from the beginning.
    /// </summary>
    internal void ClearCatchUpSkips() => _catchUpSkipRound = null;

    bool HasCatchUpSkip(Key partition) => _catchUpSkipRound?.Skips.GetValueOrDefault(partition).HandedOut == true;

    HashSet<Key> CatchUpCoverageExclusions() => _catchUpSkipRound is { } round
        ? [.. round.Skips.Where(_ => _.Value.HandedOut).Select(_ => _.Key)]
        : [];

    /// <summary>
    /// Remembers stored failures handed out while catch-up is preparing or running.
    /// </summary>
    /// <param name="failed">The failed partitions in the list being returned.</param>
    /// <remarks>
    /// Operator retry and production catch-up use the same list. If one reads before recovery and the walk reads
    /// after it, settlement can deliver an event twice. This is accepted rather than changing the grain contract.
    /// </remarks>
    void RecordCatchUpSkips(IEnumerable<Key> failed)
    {
        if (_catchUpSkipRound is not { Concluding: false } round) return;
        foreach (var partition in failed)
        {
            var skip = round.Skips.GetValueOrDefault(partition);
            round.Skips[partition] = skip with { HandedOut = true };
        }
    }

    void RecordCatchUpSkipReach(Key partition, EventSequenceNumber reach)
    {
        if (reach.IsActualValue && _catchUpSkipRound is { } round &&
            round.Skips.TryGetValue(partition, out var skip) && (skip.Reach is null || reach > skip.Reach))
        {
            round.Skips[partition] = skip with { Reach = reach };
        }
    }

    static EventSequenceNumber FirstUnsettledEvent(CatchUpSkipRound round, CatchUpSkip skip) => skip.Reach?.Next() ?? round.From;

    async Task FinishCatchUpSkips(CatchUpSkipRound? round, EventSequenceNumber through)
    {
        if (round is not { Concluding: false } || !ReferenceEquals(round, _catchUpSkipRound))
        {
            await DrainCatchUpPartitionReplays();
            return;
        }

        round.Concluding = true;
        try
        {
            await DrainCatchUpPartitionReplays();
            await SettleCatchUpSkips(round, through);
        }
        finally
        {
            AbandonCatchUpSkipRound(round);
        }
    }

    async Task SettleCatchUpSkips(CatchUpSkipRound round, EventSequenceNumber through)
    {
        if (!through.IsActualValue) return;
        foreach (var partition in round.Skips.Keys.ToArray())
        {
            if (!ReferenceEquals(round, _catchUpSkipRound)) return;
            var skip = round.Skips[partition];
            if (skip.HandedOut && !CatchUpSkipHasOwner(partition))
            {
                var from = FirstUnsettledEvent(round, skip);
                if (from <= through && !await SettleCatchUpSkip(round, partition, from, through) &&
                    ReferenceEquals(round, _catchUpSkipRound) && !CatchUpSkipHasOwner(partition))
                {
                    QueueHeldBackRange(partition, from, through);
                }
            }

            round.Skips.Remove(partition);
        }
    }

    async Task<bool> SettleCatchUpSkip(CatchUpSkipRound round, Key partition, EventSequenceNumber from, EventSequenceNumber through)
    {
        string[] messages;
        string stackTrace = string.Empty;
        var starting = false;
        try
        {
            var next = await NextEventForPartitionCatchUp(partition, from);
            if (!ReferenceEquals(round, _catchUpSkipRound) || CatchUpSkipHasOwner(partition)) return true;
            if (next.TryGetResult(out var first))
            {
                if (!first.IsActualValue || first > through) return true;
                starting = true;
                var result = await TryStartCatchupJob(partition, from);
                if (result is PartitionCatchUpStart.Started or PartitionCatchUpStart.OwnedByReplay) return true;
                if (result == PartitionCatchUpStart.Deferred) return false;
                messages = ["Could not start catch-up for a partition skipped by the catch-up walk"];
            }
            else
            {
                if (next.TryGetError(out var error) && error == GetSequenceNumberError.NotFound) return true;
                messages = ["Could not look up events for a partition skipped by the catch-up walk"];
            }
        }
        catch (Exception exception)
        {
            messages = [exception.Message];
            stackTrace = exception.StackTrace ?? string.Empty;
        }

        if (!ReferenceEquals(round, _catchUpSkipRound) || (!starting && CatchUpSkipHasOwner(partition))) return true;
        if (!IsObserverLive() || _isFastForwarding) return false;
        if (starting)
        {
            if (Failures.IsFailed(partition) || State.ReplayingPartitions.Contains(partition)) return true;
            ReleaseCatchUpHold(partition);
        }
        // Use the same guarded failure-write path as missed-delivery repair.
        await PartitionFailed(partition, from, messages, stackTrace);
        await DrainCatchUpPartitionReplay(partition, from);
        return true;
    }

    bool CatchUpSkipHasOwner(Key partition) =>
        Failures.IsFailed(partition) || State.CatchingUpPartitions.Contains(partition) || HasPartitionCatchUpClaim(partition) ||
        State.RunningState == ObserverRunningState.Replaying || State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition);

    enum PartitionCatchUpStart
    {
        Deferred,
        OwnedByReplay,
        Started,
        Failed
    }

    sealed class CatchUpSkipRound(EventSequenceNumber from)
    {
        public EventSequenceNumber From { get; } = from;

        public Dictionary<Key, CatchUpSkip> Skips { get; } = [];

        public bool Concluding { get; set; }
    }

    readonly record struct CatchUpSkip(EventSequenceNumber? Reach, bool HandedOut);
}
