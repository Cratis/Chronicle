// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Pausing a full replay while no client is connected, and replacing a paused one that no longer fits the client.
/// </content>
public partial class Observer
{
    // Kept apart from the watchdog's restarts: the watchdog records one of its own right before it routes the observer
    // into the replay, which would otherwise hold the replacement back for as long as the watchdog keeps trying.
    readonly ReplayRestartBackoff _replayReplacements = new();
    readonly HashSet<JobId> _discardedPausedReplays = [];

    /// <summary>
    /// Records that a paused replay is to be replaced, unless the previous replacements hold this one back.
    /// </summary>
    /// <returns>True if the paused replay may be replaced now.</returns>
    /// <remarks>
    /// Client versions with different event types taking turns would otherwise start the replay again every time one connects.
    /// </remarks>
    internal bool TryRecordPausedReplayReplacement()
    {
        var now = StalledJobsTimeProvider.GetUtcNow();
        if (!_replayReplacements.IsDue(now))
        {
            return false;
        }

        _replayReplacements.Record(now);
        return true;
    }

    /// <summary>
    /// Remembers a paused replay job that is being deleted, so that its cancellation does not end the replay it is replaced by.
    /// </summary>
    /// <param name="jobId">The job being deleted.</param>
    internal void DiscardPausedReplay(JobId jobId) => _discardedPausedReplays.Add(jobId);

    /// <summary>
    /// Forgets that a paused replay job was to be deleted, because it was not and now runs the replay again. A later cancellation of it counts.
    /// </summary>
    /// <param name="jobId">The job that runs the replay.</param>
    internal void KeepPausedReplay(JobId jobId) => _discardedPausedReplays.Remove(jobId);

    async Task StopReplayForPause(JobId jobId)
    {
        try
        {
            var result = await _jobsManager.Stop(jobId);
            if (result.TryGetError(out var error) && error is not (StopJobError.JobIsCompleted or StopJobError.JobIsNotRunning))
            {
                logger.ReplayPauseWasRefused(jobId, _observerId, error);
            }
        }
        catch (Exception exception)
        {
            logger.FailedStoppingReplayForPause(jobId, _observerId, exception);
        }
    }
}
