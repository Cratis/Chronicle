// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Spaces out the replays that follow failed ones, also after the observer or its silo restarted.
/// </content>
public partial class Observer
{
    JobId _reportedFailedReplay = JobId.NotSet;

    /// <summary>
    /// Holds the next replay back when the last ones failed, and reports the last failure once.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// When the stored jobs cannot be read, only the restarts this activation remembers space out the replays.
    /// </remarks>
    async Task HoldReplayBackAfterFailedReplays()
    {
        try
        {
            var stored = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetJobsOf<IReplayObserver>(JobStatus.Failed);
            if (stored.TryGetException(out var failure))
            {
                logger.FailedReplaysNotRead(failure);
                return;
            }

            stored.TryGetResult(out var jobs);
            if (IsQuarantined || FailedReplays.SeriesIn(jobs, _observerKey) is not { } failed)
            {
                return;
            }

            _replayRestarts.HoldUntil(failed.NextReplay);
            if (_reportedFailedReplay == failed.LastJob)
            {
                return;
            }

            _reportedFailedReplay = failed.LastJob;
            var now = StalledJobsTimeProvider.GetUtcNow();
            logger.ReplayFailedAndObserverIsHeld(
                _observerId,
                _observerKey.EventStore,
                _observerKey.Namespace,
                failed.Count,
                failed.LastJob,
                failed.Reason,
                (failed.NextReplay > now ? failed.NextReplay : now).ToString("u", CultureInfo.InvariantCulture));
        }
#pragma warning disable CA1031 // A replay is owed; not knowing how many failed must not keep it from starting.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.FailedReplaysNotRead(exception);
        }
    }

    /// <summary>
    /// Checks whether the replay this observer is in ended as a failed job, so nothing replays it.
    /// </summary>
    /// <returns>True if a replay is owed and no job owns it.</returns>
    async Task<bool> IsHeldByFailedReplay()
    {
        if (State.RunningState != ObserverRunningState.Replaying) return false;

        var lastReplay = (await GetStates()).OfType<States.Replay>().First().LastStartedJobId;
        if (lastReplay == JobId.NotSet) return false;

        var stored = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetJob(lastReplay);
        return stored.TryGetResult(out var job) && job.Status == JobStatus.Failed && State.RunningState == ObserverRunningState.Replaying;
    }
}
