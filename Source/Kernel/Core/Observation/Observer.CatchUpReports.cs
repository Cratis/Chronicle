// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Reports from catch-up jobs that may arrive more than once.
/// </content>
/// <remarks>
/// A job reports again when it did not get the answer to its first report, which says nothing about whether the report
/// was applied. The handled reports are remembered in memory only. After a reactivation a repeat is taken as a round of
/// its own, which moves nothing but may count one extra round.
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// How long a handled report is remembered. Longer than a job keeps reporting, response timeouts included.
    /// </summary>
    static readonly TimeSpan _catchUpReportRetention = TimeSpan.FromMinutes(10);

    readonly Dictionary<CatchUpReport, (Task Handover, DateTimeOffset Received)> _catchUpReports = [];

    /// <summary>
    /// Hands over a report once, however many times the job sends it.
    /// </summary>
    /// <param name="report">The report from the job.</param>
    /// <returns>The handover; the same one for a repeat, so every caller sees it fail and the job tries again.</returns>
    async Task HandOverOnce(CatchUpReport report)
    {
        if (report.JobId == JobId.NotSet)
        {
            await HandOverReportedCatchUp(report);
            return;
        }

        ForgetOldCatchUpReports();
        if (_catchUpReports.TryGetValue(report, out var known))
        {
            await known.Handover;
            return;
        }

        var handover = HandOverReportedCatchUp(report);
        _catchUpReports[report] = (handover, StalledJobsTimeProvider.GetUtcNow());
        try
        {
            await handover;
        }
        catch
        {
            // Nothing says the report was applied, so the next attempt hands over again. The job may have registered again
            // and reported the same position meanwhile; that report is not this handover's to forget.
            if (_catchUpReports.TryGetValue(report, out var current) && current.Handover == handover)
            {
                _catchUpReports.Remove(report);
            }

            throw;
        }
    }

    /// <summary>
    /// Forgets the reports of a job that has registered its scope again.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the job.</param>
    /// <remarks>A stopped job keeps its id when it is resumed, so its next report ends a new round even at the same position.</remarks>
    void ForgetCatchUpReportsFrom(JobId jobId)
    {
        foreach (var report in _catchUpReports.Keys.Where(_ => _.JobId == jobId).ToArray())
        {
            _catchUpReports.Remove(report);
        }
    }

    void ForgetOldCatchUpReports()
    {
        var oldest = StalledJobsTimeProvider.GetUtcNow() - _catchUpReportRetention;
        foreach (var (report, (handover, received)) in _catchUpReports.ToArray())
        {
            if (handover.IsCompleted && received < oldest)
            {
                _catchUpReports.Remove(report);
            }
        }
    }

    /// <summary>
    /// Checks whether a replay of the whole observer is running or being started.
    /// </summary>
    /// <returns>True if a replay decides what happens next, false if not.</returns>
    /// <remarks>
    /// A replay that failed to start leaves the replaying running state behind. Nothing drives the observer forward then,
    /// so a catch-up report has to route it as usual.
    /// </remarks>
    async Task<bool> IsReplayInCharge() =>
        State.IsReplaying || (IsObserverReplaying() && !(await GetStates()).OfType<Replay>().First().EntryFailed);

    /// <summary>
    /// Ends what a concluded catch-up job held for itself when a replay of the whole observer has taken over.
    /// </summary>
    /// <remarks>
    /// The replay owns the position, the partitions and the routing until it ends, and starts the held recoveries then.
    /// </remarks>
    void EndCatchUpReplacedByReplay()
    {
        ResetRegisteredCatchUp();
        _isPreparingCatchup = false;
        _preparingCatchUpFrom = null;
        NotePreparationEnded();
    }

    record CatchUpReport(JobId JobId, EventSequenceNumber LastHandled, EventSequenceNumber LastScanned);
}
