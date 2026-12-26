// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Keeps the partition replays that were asked for while other work held the partition.
/// </content>
public partial class Observer
{
    readonly List<PartitionRepairState> _partitionRepairs = [];
    readonly Dictionary<Key, PartitionRepairState> _runningPartitionRepairs = [];
    readonly Dictionary<PartitionRepairState, RepairWait> _waitingPartitionRepairs = [];

    enum RepairWait
    {
        None = 0,
        Unproved = 1,
        FailedPartition = 2,
        Quarantine = 3,
        NotStarted = 4
    }

    bool CanStartPartitionRepairs => CanGrantClaims() && Definition.IsReplayable && HasLiveSubscription &&
        !IsWithoutClient && !IsQuarantined && !IsObserverReplaying();

    bool HasStartablePartitionRepairs => CanStartPartitionRepairs && PartitionsWithQueuedReplay().Any(partition =>
        !State.ReplayingPartitions.Contains(partition) && !IsHeldByCatchUp(partition) && NextPartitionRepair(partition) is not null);

    bool HasPartitionRepairWaitingForWatchdog => CanStartPartitionRepairs && _waitingPartitionRepairs.ContainsValue(RepairWait.NotStarted);

    static bool SameCoverage(PartitionRepairCoverage? left, PartitionRepairCoverage right) =>
        left is not null && left.Through == right.Through && left.RetainOtherCounts == right.RetainOtherCounts && left.EventTypes.SequenceEqual(right.EventTypes);

    static bool ReplayReadCoverage(PartitionRepairState repair, ReplayObserverPartitionRequest request) =>
        repair.Partition == request.Key && request.FromSequenceNumber == EventSequenceNumber.First &&
        repair.Coverage is { } coverage && request.ToSequenceNumber >= coverage.Through &&
        (!coverage.RetainOtherCounts ? request.ReplaysAllEventTypes : coverage.EventTypes.All(eventType => request.EventTypes.Contains(eventType)));

    void RestorePartitionRepairs() => _partitionRepairs.AddRange(State.PartitionRepairs ?? []);

    PartitionRepairState[]? PartitionRepairsSnapshot() => _partitionRepairs.Count == 0 ? null : _partitionRepairs.ToArray();

    bool HasQueuedPartitionReplay(Key partition) => _partitionRepairs.Exists(repair => repair.Partition == partition);

    bool HasPartitionRepairBeforeLiveDelivery(Key partition) => Definition.IsReplayable && _partitionRepairs.Exists(repair =>
        repair.Partition == partition && repair.Coverage is not null &&
        _waitingPartitionRepairs.GetValueOrDefault(repair) != RepairWait.Unproved);

    Key[] PartitionsWithQueuedReplay() => _partitionRepairs.Select(repair => repair.Partition).Distinct().ToArray();

    void ForgetQueuedPartitionReplays()
    {
        _partitionRepairs.Clear();
        _runningPartitionRepairs.Clear();
        _waitingPartitionRepairs.Clear();
    }

    async Task QueuePartitionReplay(Key partition, PartitionRepairCoverage coverage)
    {
        var index = _partitionRepairs.FindIndex(repair => repair.Partition == partition && SameCoverage(repair.Coverage, coverage));
        var repair = new PartitionRepairState(partition, PartitionRepairReason.Requested, PartitionRepairScope.Partition, coverage, _shadowClaims.Snapshot().Revision);
        PartitionRepairState? previous = null;
        var previousWait = RepairWait.None;
        if (index < 0)
        {
            _partitionRepairs.Add(repair);
        }
        else
        {
            previous = _partitionRepairs[index];
            _waitingPartitionRepairs.Remove(previous, out previousWait);
            _partitionRepairs[index] = repair;
            if (previousWait == RepairWait.NotStarted) _waitingPartitionRepairs[repair] = previousWait;
        }

        try
        {
            var writes = _persistedStateWrites;
            await WriteStateAsync();
            if (writes == _persistedStateWrites || !CanGrantClaims())
            {
                throw new InvalidOperationException("The observer could not persist its partition repair.");
            }
        }
        catch
        {
            RestoreReplacedPartitionRepair(repair, previous, previousWait);
            throw;
        }
    }

    void RestoreReplacedPartitionRepair(PartitionRepairState repair, PartitionRepairState? previous, RepairWait previousWait)
    {
        // A release can settle other entries while the write is pending. Do not undo a newer change to this entry.
        var index = _partitionRepairs.FindIndex(entry => ReferenceEquals(entry, repair));
        if (index < 0) return;

        _waitingPartitionRepairs.Remove(repair);
        if (previous is null)
        {
            _partitionRepairs.RemoveAt(index);
        }
        else
        {
            _partitionRepairs[index] = previous;
            if (previousWait != RepairWait.None) _waitingPartitionRepairs[previous] = previousWait;
        }

        State = State with { PartitionRepairs = PartitionRepairsSnapshot() };
        RecordedHandlingState();
    }

    PartitionRepairState? NextPartitionRepair(Key partition) => _runningPartitionRepairs.ContainsKey(partition) ||
        _waitingPartitionRepairs.Any(entry => entry.Key.Partition == partition && entry.Value == RepairWait.NotStarted)
        ? null
        : _partitionRepairs.Find(repair => repair.Partition == partition && repair.Coverage is not null && !IsWaiting(repair));

    bool IsWaiting(PartitionRepairState repair) => _waitingPartitionRepairs.TryGetValue(repair, out var wait) && wait switch
    {
        RepairWait.FailedPartition => Failures.TryGet(repair.Partition, out _),
        RepairWait.Quarantine => IsQuarantined,
        _ => true
    };

    bool HasRepairForClaim(Key partition, ulong epoch) => _partitionRepairs.Exists(repair => repair.Partition == partition && repair.RequestedAt.Value < epoch);

    async Task<bool> ReplayFinishedReading(JobId jobId)
    {
        var jobs = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
        var read = await jobs.Read<JobStateWithLastHandledEvent>(jobId);
        return read.TryGetResult(out var proof) && proof.HandledAllEvents;
    }

    void SettlePartitionRepairs(Key partition, ReplayObserverPartitionRequest request, ulong epoch, JobId jobId, bool finished)
    {
        var replayEpoch = new ReplayEpoch(jobId.Value);
        Failures.TryGet(partition, out var failure);
        var ownsFailure = failure?.ReplayEpoch == replayEpoch;
        var wait = ownsFailure ? null : RepairWaitForCompletion(finished, failure?.Deferral is not null);
        foreach (var repair in _partitionRepairs.Where(repair => repair.RequestedAt.Value < epoch && ReplayReadCoverage(repair, request)).ToArray())
        {
            if (wait is { } reason) _waitingPartitionRepairs[repair] = reason;
            else RemovePartitionRepair(repair);
        }
    }

    RepairWait? RepairWaitForCompletion(bool finished, bool hasDeferral) => (IsQuarantined, hasDeferral, finished) switch
    {
        (_, true, _) => RepairWait.FailedPartition,
        (true, _, _) => RepairWait.Quarantine,
        (_, _, false) => RepairWait.Unproved,
        _ => null
    };

    void BlockUnprovedPartitionRepairs(Key partition, ulong epoch)
    {
        foreach (var repair in _partitionRepairs.Where(repair => repair.Partition == partition && repair.RequestedAt.Value < epoch))
        {
            _waitingPartitionRepairs.TryAdd(repair, RepairWait.Unproved);
        }
    }

    void AbandonRunningPartitionRepair(Key partition, RepairWait? wait = RepairWait.Unproved)
    {
        if (!_runningPartitionRepairs.Remove(partition, out var repair) || !_partitionRepairs.Exists(entry => ReferenceEquals(entry, repair))) return;
        if (wait is { } reason) _waitingPartitionRepairs.TryAdd(repair, reason);
        else RemovePartitionRepair(repair);
    }

    void RemovePartitionRepair(PartitionRepairState repair)
    {
        _waitingPartitionRepairs.Remove(repair);
        _partitionRepairs.Remove(repair);
    }
}
