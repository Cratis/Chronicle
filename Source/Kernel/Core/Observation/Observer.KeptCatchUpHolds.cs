// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Keeps the hold of a partition whose own catch-up is done while an observer-wide catch-up can still be running.
/// </content>
/// <remarks>
/// An observer-wide catch-up leaves out the partitions that catch up on their own. Released before that catch-up concludes, such
/// a partition could get a later event in front of an earlier one, or miss the events the catch-up has already passed (#7210).
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// Finds the partitions that catch up on their own, which an observer-wide catch-up must leave out.
    /// </summary>
    /// <returns>The held partitions with a catch-up of their own.</returns>
    /// <remarks>
    /// Claims that could not be restored can not tell those partitions from the ones the observer-wide catch-up registered itself.
    /// A replay of the observer covers every partition, so it leaves none of them out.
    /// </remarks>
    IEnumerable<Key> PartitionsCatchingUpOnTheirOwn() =>
        _claimsTrusted && !IsObserverReplaying() ? State.CatchingUpPartitions.Where(HasPartitionCatchUpClaim) : [];

    bool MayHaveLiveObserverCatchUp() =>
        _isPreparingCatchup || _pendingCatchUpAcquisition is not null || _registeredCatchUpJob != JobId.NotSet ||
        (_walkingEveryPartition && !_catchUpWalkConcluded) || _catchUpHandoversInFlight > 0 ||
        _shadowClaims.ObserverWide is { Holder: ClaimHolderKind.ObserverCatchUp };

    /// <summary>
    /// Keeps a partition held after its own catch-up, when an observer-wide catch-up can still be running.
    /// </summary>
    /// <param name="partition">The partition that caught up.</param>
    /// <param name="through">The furthest event its catch-up read or handled.</param>
    /// <returns>True when the hold is kept; false when the partition can be released now.</returns>
    /// <remarks>
    /// The position is only kept in memory. If the activation is lost, the claim makes routing settle the partition from where its
    /// catch-up started, or record it as failed when that is not known. The shared cursor does not move, as the observer-wide
    /// catch-up can still have events of other partitions to deliver before it. With claims that could not be restored, the
    /// observer-wide catch-up does not leave the partition out, so the hold would protect nothing.
    /// </remarks>
    async Task<bool> KeepHoldWhileObserverCatchesUp(Key partition, EventSequenceNumber through)
    {
        if (!_claimsTrusted || !MayHaveLiveObserverCatchUp() || Failures.IsFailed(partition) || !State.CatchingUpPartitions.Contains(partition) ||
            _shadowClaims.ClaimFor(partition) is not { Holder: ClaimHolderKind.PartitionCatchUp } claim)
        {
            return false;
        }

        // A requested replay reads the whole partition. Only a walk over every partition would hold it back anyway.
        if (_pendingPartitionReplays.ContainsKey(partition) && !_walkingEveryPartition) return false;

        _lostObserverCatchUps[partition] = (claim.Epoch, PositionToContinueFrom(partition, claim, through), Reported: true);
        _ownerlessCatchUps.Add(partition);
        _startsWithoutJob.Remove(partition);
        CompleteHeldBackDelivery(partition, through);
        logger.KeepingHoldWhileObserverCatchesUp(partition, through);

        // The handover may already have settled what was kept, and need not route.
        if (_catchUpHandoversInFlight > 0)
        {
            _holdsToSettle.Enqueue(partition);
            ScheduleSettlingOfOwnerlessCatchUps(_settlingRetryDelay);
        }

        await WriteStateAsync();
        return true;
    }

    EventSequenceNumber PositionToContinueFrom(Key partition, PartitionClaim claim, EventSequenceNumber through)
    {
        var position = through.IsActualValue ? through.Next() : claim.ResumePosition;
        if (!position.IsActualValue) position = EventSequenceNumber.First;
        return _lostObserverCatchUps.TryGetValue(partition, out var known) && known.Epoch == claim.Epoch && known.Position > position
            ? known.Position
            : position;
    }

    bool HasReportedItsCatchUp(Key partition) =>
        _lostObserverCatchUps.TryGetValue(partition, out var known) && known.Reported && _shadowClaims.ClaimFor(partition)?.Epoch == known.Epoch;

    /// <summary>
    /// Finds the partitions whose own catch-up is done but that are still held, also while its job is still listed as running.
    /// </summary>
    /// <param name="state">The <see cref="ObserverState"/> routing works on.</param>
    /// <returns>The kept partitions.</returns>
    Key[] KeptCatchUps(ObserverState state) => [.. _lostObserverCatchUps.Keys.Where(_ => IsKept(state, _))];

    bool IsKept(ObserverState state, Key partition) =>
        HasReportedItsCatchUp(partition) && state.CatchingUpPartitions.Contains(partition) &&
        !HasStoredFailure(partition) && !state.ReplayingPartitions.Contains(partition);

    /// <summary>
    /// Settles the partitions that waited for the observer-wide catch-up that concludes now.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// It has to happen before the observer routes. Under steady appends every routing starts another observer-wide catch-up, and
    /// a partition that waits for that one as well would never be settled. The partitions furthest behind go first.
    /// </remarks>
    async Task SettleHoldsThatWaitedForObserverCatchUp()
    {
        var waiting = _lostObserverCatchUps
            .Where(_ => _ownerlessCatchUps.Contains(_.Key) && _shadowClaims.ClaimFor(_.Key)?.Epoch == _.Value.Epoch)
            .OrderBy(_ => _.Value.Position)
            .Select(_ => _.Key)
            .ToArray();
        if (waiting.Length == 0) return;

        var queued = _holdsToSettle.ToArray();
        _holdsToSettle.Clear();
        foreach (var partition in waiting.Union(queued)) _holdsToSettle.Enqueue(partition);
        await SettleNextHolds();
    }
}
