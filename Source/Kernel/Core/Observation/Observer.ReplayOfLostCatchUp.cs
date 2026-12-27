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
    /// How long a replay in place of a lost catch-up waits for its job to be stored when the start gave no answer, and then
    /// how long it waits without the claim of that job. Far longer than a grain call or a write takes.
    /// </summary>
    static readonly TimeSpan _longestWaitForReplayStart = TimeSpan.FromMinutes(5);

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

    /// <summary>
    /// Checks whether a replay in place of a lost catch-up has waited so long for its job that the job is not coming.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="start">The start that gave no answer.</param>
    /// <returns>True when the partition is to be settled without the job, false to keep waiting.</returns>
    /// <remarks>
    /// No one asked for this replay, so no one is watching it. It is settled as after a restart: the partition fails, and
    /// the retry rebuilds the read model. A replay an operator asked for stays held, unless it was already waiting and
    /// runs before this one: then the retry, which rebuilds the read model from every event, stands in for both.
    /// </remarks>
    bool HasWaitedLongEnoughForStart(Key partition, ReplayHold start) =>
        (start.TookClaimAway || (_replaysOfLostCatchUps.TryGetValue(partition, out var replay) && !replay.Refused)) &&
        _clock.GetElapsedTime(start.WaitingSince) >= start.WaitDuration;

    /// <summary>
    /// Gives the hold of a replay a new claim, so that a job of the start that gave no answer can no longer run or store anything.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="start">The start that gave no answer.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Such a job can be past its last look at the claim. The partition stays held for another wait, so that its write is
    /// done before a retry writes. A read model the retry removes has no position left to refuse an older one.
    /// </remarks>
    async Task TakeClaimFromLateStart(Key partition, ReplayHold start)
    {
        try
        {
            await TryTakeClaimForReplayWait(partition);
        }
        catch
        {
            // The new claim may not be stored, so the job can still run. The next tick takes the claim away again.
            if (PartitionReplayEpoch(partition) is { } current)
            {
                _unconfirmedReplayStarts[partition] = new(current.Value) { WaitingSince = start.WaitingSince, Reported = true };
            }

            throw;
        }
    }

    async Task BeginOwnerlessReplayWait(Key partition, ulong? epoch)
    {
        if (!HoldsReplay(partition, epoch)) return;

        try
        {
            if (await TryTakeClaimForReplayWait(partition)) return;
        }
        catch
        {
            // The grant may have changed the epoch in memory without storing it.
            RepairOwnerlessReplayLater(partition, PartitionReplayEpoch(partition)?.Value);
            throw;
        }

        KeepOwnerlessReplayHoldForNow(partition, PartitionReplayEpoch(partition)?.Value, "ClaimNotStored");
    }

    async Task<bool> TryTakeClaimForReplayWait(Key partition)
    {
        var until = _clock.GetUtcNow() + _longestWaitForReplayStart;
        var epochs = await GrantPartitions([partition], ClaimHolderKind.PartitionReplay, ShadowResumePosition(), until);
        if (epochs[partition] is not { } epoch || !HoldsReplay(partition, epoch)) return false;

        _unconfirmedReplayStarts[partition] = new(epoch) { WaitingSince = _clock.GetTimestamp(), Reported = true, TookClaimAway = true };
        logger.WaitingToRebuildAfterMissingReplayJob(partition, until);
        return true;
    }

    /// <summary>
    /// Converts each stored end into an elapsed-time wait, once per activation. A clock change must not extend it.
    /// </summary>
    void RestoreOwnerlessReplayWaits()
    {
        if (!_claimsTrusted) return;

        var now = _clock.GetUtcNow();
        var timestamp = _clock.GetTimestamp();
        foreach (var claim in State.PartitionClaims ?? [])
        {
            if (claim is not { Holder: ClaimHolderKind.PartitionReplay, WaitsUntil: { } until } || !HoldsReplay(claim.Partition, claim.Epoch.Value)) continue;

            var remaining = until - now;
            _unconfirmedReplayStarts[claim.Partition] = new(claim.Epoch.Value)
            {
                WaitingSince = timestamp,
                WaitDuration = remaining > _longestWaitForReplayStart ? _longestWaitForReplayStart : remaining,
                Reported = true,
                TookClaimAway = true
            };
        }
    }

    /// <summary>
    /// Checks whether a partition is held after taking the claim away from the missing replay job.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <returns>True during that wait, false otherwise.</returns>
    /// <remarks>
    /// No replay of the partition is admitted then, so a deferral from one comes from a job that lost its claim. Recorded,
    /// it would refuse the failure that ends the wait, and the partition would stay held.
    /// </remarks>
    bool IsWaitingWithoutClaimOfLateStart(Key partition) =>
        _unconfirmedReplayStarts.TryGetValue(partition, out var start) && start.TookClaimAway && HoldsReplay(partition, start.Epoch);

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
