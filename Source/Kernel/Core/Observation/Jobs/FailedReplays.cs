// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents the replays of one observer that failed one after the other, read from its stored replay jobs.
/// </summary>
/// <remarks>
/// The jobs outlive the observer's activation and the silo, so the delay before the next replay keeps growing across restarts.
/// </remarks>
/// <param name="Count">The number of replays that failed in a row, of those that are still stored.</param>
/// <param name="LastJob">The job of the last one.</param>
/// <param name="LastFailed">When the last one failed.</param>
/// <param name="Reason">Why the last one failed.</param>
internal sealed record FailedReplays(int Count, JobId LastJob, DateTimeOffset LastFailed, string Reason)
{
    /// <summary>
    /// The longest time from the end of one failed replay to the start of the next for them to count as one series.
    /// </summary>
    internal static readonly TimeSpan LongestGap = ReplayRestartBackoff.MaxDelay * 2;

    /// <summary>
    /// Gets when the next replay is due.
    /// </summary>
    internal DateTimeOffset NextReplay => LastFailed + ReplayRestartBackoff.DelayAfter(Count);

    /// <summary>
    /// Gets the failed replays of an observer, the last one first.
    /// </summary>
    /// <param name="jobs">The jobs to look in.</param>
    /// <param name="observerKey">The observer.</param>
    /// <returns>The jobs of the failed replays.</returns>
    internal static IEnumerable<JobState> Of(IEnumerable<JobState> jobs, ObserverKey observerKey) => jobs
        .Where(job => job.Status == JobStatus.Failed && IsReplayOf(job, observerKey))
        .OrderByDescending(EndedAt);

    /// <summary>
    /// Checks whether the read model of a failed replay may be live, because no later replay put its own in place.
    /// </summary>
    /// <param name="jobs">The failed and the successful jobs to look in.</param>
    /// <param name="observerKey">The observer.</param>
    /// <param name="before">When the replay that asks was created.</param>
    /// <returns>True if it may be.</returns>
    /// <remarks>
    /// A replay that was replaced by a newer one also ends successfully, but puts nothing in place. It is still running when the
    /// newer one is created, so only a replay that ended before that counts.
    /// </remarks>
    internal static bool MayHaveLeftTheirReadModelLive(IEnumerable<JobState> jobs, ObserverKey observerKey, DateTimeOffset before)
    {
        var replays = jobs.Where(job => IsReplayOf(job, observerKey)).ToArray();
        return replays.Any(unconfirmed =>
            unconfirmed.Status == JobStatus.Failed &&
            ReplayCouldNotBeEnded.IsPromotionNotConfirmed(unconfirmed.StatusChanges.LastOrDefault()?.ExceptionMessages ?? []) &&
            !replays.Any(later =>
                later.Status == JobStatus.CompletedSuccessfully &&
                later.Created > unconfirmed.Created &&
                EndedAt(later) < before));
    }

    /// <summary>
    /// Gets the series of failed replays that ends with the last one.
    /// </summary>
    /// <param name="jobs">The jobs to look in.</param>
    /// <param name="observerKey">The observer.</param>
    /// <returns>The series, or null if no replay failed.</returns>
    internal static FailedReplays? SeriesIn(IEnumerable<JobState> jobs, ObserverKey observerKey)
    {
        var failed = Of(jobs, observerKey).ToArray();
        if (failed.Length == 0)
        {
            return null;
        }

        // A replay can take hours, so the time between two of them is measured from the end of one to the start of the next.
        var count = 1;
        while (count < failed.Length && failed[count - 1].Created - EndedAt(failed[count]) <= LongestGap)
        {
            count++;
        }

        var last = failed[0];
        return new(count, last.Id, EndedAt(last), string.Join(' ', last.StatusChanges.LastOrDefault()?.ExceptionMessages ?? []));
    }

    static bool IsReplayOf(JobState job, ObserverKey observerKey) =>
        job.Request is ReplayObserverRequest request && request.ObserverKey == observerKey;

    static DateTimeOffset EndedAt(JobState job) => job.StatusChanges.LastOrDefault()?.Occurred ?? job.Created;
}
