// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly Dictionary<Key, CatchUpSkip> _catchUpSkips = [];
    readonly Dictionary<Key, EventSequenceNumber> _settlingCatchUpSkips = [];
    CatchUpSkipRound? _catchUpSkipRound;
    bool _recordingCatchUpSkips;

    void BeginRecordingCatchUpSkips(EventSequenceNumber from)
    {
        // A superseded handover must not settle the new walk's keys. Return its detached work before stamping the new round.
        foreach (var (partition, unsettledFrom) in _settlingCatchUpSkips)
        {
            _catchUpSkips.Add(partition, new(unsettledFrom, null, false));
        }
        _settlingCatchUpSkips.Clear();

        foreach (var partition in _catchUpSkips.Keys.ToArray())
        {
            var unsettledFrom = FirstUnsettledEvent(_catchUpSkips[partition], _catchUpSkipRound);
            if (unsettledFrom is null) _catchUpSkips.Remove(partition);
            else _catchUpSkips[partition] = new(unsettledFrom, null, false);
        }

        _catchUpSkipRound = new(from);
        _recordingCatchUpSkips = true;
        foreach (var failure in Failures.Partitions)
        {
            _catchUpSkips.TryAdd(failure.Partition, new(null, null, false));
        }
    }

    /// <summary>
    /// Remembers stored failures handed out while catch-up is preparing or running.
    /// </summary>
    /// <param name="failed">The failed partitions in the list being returned.</param>
    /// <remarks>
    /// Operator retry and production catch-up use the same list. If one reads before recovery and the walk reads
    /// after it, settlement can deliver an event twice, even though the walk did not actually skip it.
    /// </remarks>
    void RecordCatchUpSkips(IEnumerable<Key> failed)
    {
        if (!_recordingCatchUpSkips) return;
        foreach (var partition in failed)
        {
            var skip = _catchUpSkips.GetValueOrDefault(partition);
            _catchUpSkips[partition] = skip with { HandedOut = true };
        }
    }

    void RecordCatchUpSkipReach(Key partition, EventSequenceNumber reach)
    {
        if (reach.IsActualValue && _catchUpSkips.TryGetValue(partition, out var skip) && (skip.Reach is null || reach > skip.Reach))
        {
            _catchUpSkips[partition] = skip with { Reach = reach };
        }
    }

    static EventSequenceNumber? FirstUnsettledEvent(CatchUpSkip skip, CatchUpSkipRound? round)
    {
        if (!skip.HandedOut || round is null) return skip.CarriedFrom;
        var from = skip.Reach is { } reach ? reach.Next() : round.From;
        return skip.CarriedFrom is { } carried && carried < from ? carried : from;
    }

    async Task SettleCatchUpSkips(CatchUpSkipRound? round, EventSequenceNumber through, bool fullyScanned)
    {
        foreach (var partition in _catchUpSkips.Keys.ToArray())
        {
            if (!ReferenceEquals(round, _catchUpSkipRound)) return;
            if (!_catchUpSkips.TryGetValue(partition, out var skip)) continue;

            var from = FirstUnsettledEvent(skip, round);
            if (from is null || CatchUpSkipHasOwner(partition) ||
                (fullyScanned && !skip.HandedOut && round is not null && round.From <= from))
            {
                _catchUpSkips.Remove(partition);
                continue;
            }
            if (!through.IsActualValue) continue;

            // Conclusions can interleave. Take this key before awaiting so only one conclusion settles it.
            _catchUpSkips.Remove(partition);
            _settlingCatchUpSkips.Add(partition, from);
            var settled = false;
            try
            {
                settled = await SettleCatchUpSkip(round, partition, from, through);
            }
            finally
            {
                if (ReferenceEquals(round, _catchUpSkipRound))
                {
                    _settlingCatchUpSkips.Remove(partition);
                    if (!settled) _catchUpSkips.Add(partition, new(from, null, false));
                }
            }
        }
    }

    async Task<bool> SettleCatchUpSkip(CatchUpSkipRound? round, Key partition, EventSequenceNumber from, EventSequenceNumber through)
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
                if (result.TryGetResult(out var started)) return started;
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
        if (starting) ReleaseCatchUpHold(partition);
        await PartitionFailed(partition, from, messages, stackTrace);
        await DrainCatchUpPartitionReplay(partition, from);
        return true;
    }

    bool CatchUpSkipHasOwner(Key partition) =>
        Failures.IsFailed(partition) || State.CatchingUpPartitions.Contains(partition) || HasPartitionCatchUpClaim(partition) ||
        State.RunningState == ObserverRunningState.Replaying || State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition);

    sealed record CatchUpSkipRound(EventSequenceNumber From);

    readonly record struct CatchUpSkip(EventSequenceNumber? CarriedFrom, EventSequenceNumber? Reach, bool HandedOut);
}
