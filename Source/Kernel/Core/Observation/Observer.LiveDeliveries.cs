// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Partial for keeping a catch-up from starting below an event a live delivery is still handing to the subscriber.
/// </content>
/// <remarks>
/// A live delivery decides to deliver, then awaits the subscriber before it moves the cursor past what it delivered. A
/// catch-up job reporting back interleaves with it and can start the next catch-up in the same turn; that catch-up would read its
/// starting point from the cursor before the live delivery has moved it, and deliver the same event again. So a catch-up
/// waits for live deliveries in flight to settle before it reads where to start.
/// </remarks>
public partial class Observer
{
    static readonly AsyncLocal<bool> _insideLiveDelivery = new();
    int _liveDeliveriesInFlight;
    TaskCompletionSource? _liveDeliveriesSettled;

    /// <summary>
    /// Gets whether an outstanding catch-up reads across all partitions.
    /// </summary>
    internal bool IsWalkingEveryPartition => _walkingEveryPartition && !_catchUpWalkConcluded;

    /// <summary>
    /// Checks whether the registered walk is still outstanding, concluding it locally if it lost its owner.
    /// </summary>
    /// <returns>True while the walk still owns delivery.</returns>
    internal async Task<bool> HasOutstandingCatchUpWalk()
    {
        while (IsWalkingEveryPartition)
        {
            var version = _catchUpRegistrationVersion;
            var claim = _shadowClaims.ObserverWide;
            var outstanding = await ClaimStillOwnsCatchUpWalk(claim);
            if (version != _catchUpRegistrationVersion || claim != _shadowClaims.ObserverWide) continue;
            if (!IsWalkingEveryPartition) return false;
            if (outstanding || _catchUpConclusionsInFlight != 0) return true;

            await AbandonCatchUpSkipRound(_catchUpSkipRound);
            if (version != _catchUpRegistrationVersion || claim != _shadowClaims.ObserverWide) continue;
            if (!IsWalkingEveryPartition) return false;
            if (_catchUpConclusionsInFlight != 0) return true;

            // Keep holding live events until routing has checked for a gap left by the walk.
            _registeredCatchUpJob = JobId.NotSet;
            _catchUpWalkConcluded = true;
        }

        return false;
    }

    /// <summary>
    /// Lets live delivery take over from a catch-up that walked every partition, once routing has found nothing left to catch up.
    /// </summary>
    /// <remarks>
    /// The walk holds live delivery back until then rather than until it concludes: an event held back after the walk read
    /// past it is behind the position the walk leaves, so routing catches it up in another walk. Resuming live delivery when
    /// the walk concluded would let a later event move the position past it, and it would never be delivered.
    /// </remarks>
    internal void ResumeLiveDeliveryAfterWalk()
    {
        if (!_catchUpWalkConcluded) return;
        _walkingEveryPartition = false;
        QueueRecoveriesReleasedByCatchUp();
    }

    async Task<bool> ClaimStillOwnsCatchUpWalk(ObserverWideClaim? claim)
    {
        if (claim is not { Holder: ClaimHolderKind.ObserverCatchUp, Job: { } jobId } ||
            (_registeredCatchUpJob != JobId.NotSet && _registeredCatchUpJob != jobId))
        {
            return false;
        }

        var jobStorage = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
        var result = await jobStorage.GetJob(jobId);
        if (result.TryGetError(out var error) && error == Cratis.Choreography.Storage.Jobs.JobError.NotFound) return false;
        result.RethrowError();

        var now = DateTimeOffset.UtcNow;
        return result.TryGetResult(out var job) && !_concludedCatchUpJobs.Contains(jobId) && job.IsLive(now) &&
            JobsManagerExtensions.IsOutstandingUnderWideClaim(job, claim, _observerKey, now, allowLegacy: true);
    }

    LiveDelivery BeginLiveDelivery()
    {
        _liveDeliveriesInFlight++;
        _liveDeliveriesSettled ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        var outer = _insideLiveDelivery.Value;
        _insideLiveDelivery.Value = true;
        return new(this, outer);
    }

    void EndLiveDelivery(bool outer)
    {
        _insideLiveDelivery.Value = outer;
        if (--_liveDeliveriesInFlight > 0)
        {
            return;
        }

        var settled = _liveDeliveriesSettled;
        _liveDeliveriesSettled = null;
        settled?.TrySetResult();
    }

    async Task LiveDeliveriesSettled()
    {
        // A catch-up started from within a live delivery would wait for itself; the delivery's own cursor update follows it.
        if (_liveDeliveriesInFlight == 0 || _insideLiveDelivery.Value || _liveDeliveriesSettled is not { } settled)
        {
            return;
        }

        logger.WaitingForLiveDeliveriesBeforeCatchUp(_liveDeliveriesInFlight);
        await settled.Task;
    }

    readonly struct LiveDelivery(Observer observer, bool outer) : IDisposable
    {
        public void Dispose() => observer.EndLiveDelivery(outer);
    }
}
