// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Replays a partition of a reducer whose catch-up was lost after it had reduced some of the events (#7153).
/// </content>
/// <remarks>
/// A reducer adds an event to the stored row, so catching up from where the lost catch-up started counts the events it had
/// already reduced twice. A replay of the partition rebuilds the row instead.
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// The partitions replayed in place of a lost catch-up, and where that catch-up has to continue if the replay does not run.
    /// A replay that was refused is not tried again for the same hold.
    /// </summary>
    readonly Dictionary<Key, (EventSequenceNumber From, bool Refused)> _replaysOfLostCatchUps = [];

    /// <summary>
    /// Replays a held partition when its reducer had already reduced events from where the catch-up has to continue.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="from">Where the partition has to continue.</param>
    /// <param name="ownership">The catch-up ownership before the jobs were read.</param>
    /// <param name="pass">The settling pass.</param>
    /// <returns>True when nothing more is to be done now, false when the partition has to catch up from the position.</returns>
    async Task<bool> ReplayedInsteadOfCaughtUp(Key partition, EventSequenceNumber from, (int Epoch, int Registration, int Handovers) ownership, SettlingPass pass)
    {
        // Without a client the catch-up is not started either, and the hold stays until the observer routes again.
        if (Definition.Type != ObserverType.Reducer || IsWithoutClient || _isFastForwarding) return false;

        if (ReasonNotToReplay(partition) is { } reason)
        {
            logger.CatchingUpReducerThatMayHaveReducedEvents(_observerKey, partition, from, reason);
            return false;
        }

        if (pass.TimeLeft <= TimeSpan.Zero)
        {
            SettleAgainLater(partition, pass);
            return true;
        }

        var claim = _shadowClaims.ClaimFor(partition)?.Epoch;
        var started = _clock.GetTimestamp();
        ReducedBeforeLoss reduced;
        try
        {
            reduced = await ReadReducedBeforeLoss(partition, from).WaitAsync(pass.TimeLeft, _clock);
        }
        catch
        {
            pass.TimeLeft = TimeSpan.Zero;
            if (_ownerlessCatchUps.Contains(partition)) SettleAgainLater(partition, pass);
            throw;
        }

        pass.TimeLeft -= _clock.GetElapsedTime(started);

        // Another catch-up or a replay may have taken the partition while the read model was read.
        if (!CanSettleOwnerlessCatchUp(partition) || State.ReplayingPartitions.Contains(partition) || _shadowClaims.ClaimFor(partition)?.Epoch != claim) return true;
        if (!IsCatchUpOwnershipUnchanged(ownership) || _walkingEveryPartition)
        {
            SettleAgainLater(partition, pass);
            return true;
        }

        if (IsWithoutClient || _isFastForwarding) return false;
        if (!reduced.MustReplay)
        {
            if (reduced.Reason is { } notEligible) logger.CatchingUpReducerThatMayHaveReducedEvents(_observerKey, partition, from, notEligible);
            return false;
        }

        await ReplayInsteadOfLostCatchUp(partition, from, pass);
        return true;
    }

    string? ReasonNotToReplay(Key partition)
    {
        if (_replaysOfLostCatchUps.TryGetValue(partition, out var replay) && replay.Refused) return "its replay was refused";
        if (!_claimsTrusted) return "the record of who owns its partitions could not be read";
        if (!Definition.IsReplayable) return "the reducer can not be replayed";
        return observerServiceClient is null || !PartitionRebuildFloor.IsReached(clusterReleases)
            ? "not every silo runs a release that can rebuild the read model of one partition"
            : null;
    }

    async Task<ReducedBeforeLoss> ReadReducedBeforeLoss(Key partition, EventSequenceNumber from)
    {
        var eligibility = await PartitionRebuildEligibility.For(_observerKey, storage, clusterReleases);
        if (!eligibility.IsEligible) return new(false, eligibility.Reason);

        // A write that is still held back would make the row look older than it is.
        await observerServiceClient!.SettleWritesFor(new(_observerKey, Definition.Type), partition);
        var position = await eligibility.Sink!.GetLastHandledPosition(partition);
        return new(position.Outcome switch
        {
            LastHandledPositionOutcome.NoRow => false,
            LastHandledPositionOutcome.Unknown => true,
            _ => position.SequenceNumber >= from
        });
    }

    async Task ReplayInsteadOfLostCatchUp(Key partition, EventSequenceNumber from, SettlingPass pass)
    {
        logger.ReplayingPartitionInsteadOfLostCatchUp(_observerKey, partition, from);

        // The hold goes from the catch-up to the replay without an await in between, so every stored state has exactly one of them.
        QueuePartitionReplay(partition, new(EventSequenceNumber.Max, [.. Definition.EventTypes], RetainOtherCounts: false));
        ReleaseCatchUpHold(partition);
        InvalidateLagGauge();
        _lostObserverCatchUps.Remove(partition);
        _replaysOfLostCatchUps[partition] = (from, Refused: false);
        try
        {
            await DrainCatchUpPartitionReplay(partition, from);
        }
        catch
        {
            pass.LooksAgainLater = true;
            throw;
        }
    }

    /// <summary>
    /// Holds a partition for its lost catch-up again, when the replay that took its place does not run.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <param name="refused">Whether the replay was refused, so it is not tried again.</param>
    /// <returns>True when the partition is held for its catch-up again, false when no replay had taken its place.</returns>
    /// <remarks>
    /// It awaits nothing, so the caller can store the state without a moment where no one holds the partition.
    /// </remarks>
    bool HoldForLostCatchUpAgain(Key partition, bool refused)
    {
        if (!_replaysOfLostCatchUps.TryGetValue(partition, out var replay) || !State.ReplayingPartitions.Remove(partition)) return false;

        State.CatchingUpPartitions.Add(partition);
        _partitionHoldsVersion++;
        InvalidateLagGauge();
        ClaimPartitionOfLostObserverCatchUp(partition, replay.From);
        _replaysOfLostCatchUps[partition] = replay with { Refused = refused };
        _ownerlessCatchUps.Add(partition);
        _holdsToSettle.Enqueue(partition);
        ScheduleSettlingOfOwnerlessCatchUps(_settlingRetryDelay);
        RecordedHandlingState();
        return true;
    }

    void SettleAgainLater(Key partition, SettlingPass pass)
    {
        _holdsToSettle.Enqueue(partition);
        pass.LooksAgainLater = true;
    }

    /// <summary>
    /// Has the replays that took the place of a lost catch-up settled when no outstanding job owns them any more.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// An operator can delete the job of a replay, and then nothing reports back. Whatever can not be read now is looked at again on the next tick.
    /// </remarks>
    async Task HandOverReplaysWithoutJob()
    {
        var held = _replaysOfLostCatchUps.Keys
            .Where(_ => State.ReplayingPartitions.Contains(_) && !HasUnconfirmedReplayStart(_))
            .Select(_ => (Partition: _, Epoch: PartitionReplayEpoch(_)))
            .ToArray();
        if (held.Length == 0 || _partitionReplayStartsInFlight > 0) return;

        try
        {
            var result = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobs();
            if (_partitionReplayStartsInFlight > 0 || !result.TryGetResult(out var jobs)) return;

            // Another replay may have taken the partition while the jobs were read, and they do not show it.
            var owned = jobs.PartitionsHeldBy<ReplayObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State);
            var ownerless = held
                .Where(_ => !owned.Contains(_.Partition) && State.ReplayingPartitions.Contains(_.Partition) &&
                    !HasUnconfirmedReplayStart(_.Partition) && PartitionReplayEpoch(_.Partition) == _.Epoch)
                .Select(_ => _.Partition)
                .ToArray();
            if (ownerless.Length > 0) ScheduleOwnerlessReplayRepair(ownerless);
        }
#pragma warning disable CA1031 // The other checks of the watchdog still have to run.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            FailedLookingUpPartitionReplayOwners(logger, exception);
        }
    }

    ClaimEpoch? PartitionReplayEpoch(Key partition) => new ObserverJobScope(ClaimHolderKind.PartitionReplay, partition).EpochIn(State);

    /// <summary>
    /// Forgets the replays of partitions that are no longer held.
    /// </summary>
    /// <param name="state">The <see cref="ObserverState"/> routing works on.</param>
    void ForgetReplaysOfReleasedCatchUps(ObserverState state)
    {
        foreach (var partition in _replaysOfLostCatchUps.Keys.Where(_ => !state.CatchingUpPartitions.Contains(_) && !state.ReplayingPartitions.Contains(_)).ToArray())
        {
            _replaysOfLostCatchUps.Remove(partition);
        }
    }

    /// <summary>
    /// What a settling pass has left. Its reads hold back live delivery, so they share one time limit.
    /// </summary>
    sealed class SettlingPass
    {
        public TimeSpan TimeLeft { get; set; } = _ownerlessReplayTimeout;

        public bool LooksAgainLater { get; set; }
    }

    sealed record ReducedBeforeLoss(bool MustReplay, string? Reason = null);
}
