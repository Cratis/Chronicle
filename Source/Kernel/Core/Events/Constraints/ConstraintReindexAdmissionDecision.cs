// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Decides which constraints of a reindex request can be rebuilt now.
/// </summary>
internal static class ConstraintReindexAdmissionDecision
{
    /// <summary>
    /// Decide, for every requested constraint, whether to start, reuse, defer or refuse it.
    /// </summary>
    /// <param name="request">The requested reindex.</param>
    /// <param name="outstanding">The outstanding reindex jobs, without those known to have ended.</param>
    /// <param name="mayHaveIndexedAnother">Whether a job may have indexed another revision of a constraint than it was asked for.</param>
    /// <returns>The <see cref="ConstraintReindexAdmissionOutcome"/>.</returns>
    public static ConstraintReindexAdmissionOutcome ForRequest(
        ReindexConstraintsRequest request,
        IEnumerable<JobState> outstanding,
        Func<JobId, ConstraintName, bool> mayHaveIndexedAnother)
    {
        var jobs = outstanding
            .Where(job => job.Request is ReindexConstraintsRequest held && held.EventSequenceId == request.EventSequenceId)
            .ToArray();
        var outcome = new ConstraintReindexAdmissionOutcome([], [], [], []);
        foreach (var change in request.Changes.DistinctBy(_ => _.Name))
        {
            var holders = jobs.Where(job => Holds(job, change.Name)).ToArray();
            var active = holders.Where(job => CanFinishReindex(job.Status)).ToArray();
            var same = Array.Find(active, job => change.Revision is not null && RevisionOf(job, change.Name) == change.Revision && !mayHaveIndexedAnother(job.Id, change.Name));
            if (same is not null)
            {
                outcome.Reused.Add((change, same));
            }
            else if (active.Length > 0)
            {
                outcome.Deferred.Add((change, active[0]));
            }
            else if (holders.Length > 0)
            {
                outcome.Refused.Add((change, holders[0]));
            }
            else
            {
                outcome.ToStart.Add(change);
            }
        }

        return outcome;
    }

    /// <summary>
    /// Get the reindex left to do, from the stored definitions, after a job ended.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> being reindexed.</param>
    /// <param name="ended">The request of the ended job, or null when only deferred work is considered.</param>
    /// <param name="definitions">The stored constraint definitions.</param>
    /// <param name="pending">The deferred changes.</param>
    /// <returns>The changes to request, each stamped with the revision of its stored definition.</returns>
    /// <remarks>
    /// A constraint of the ended job needs another run when its stored definition differs from what the job was asked
    /// for, or when the job does not say what it was asked for. A constraint that no longer applies needs none.
    /// </remarks>
    public static IReadOnlyCollection<ConstraintDefinitionChange> FollowUpFor(
        EventSequenceId eventSequenceId,
        ReindexConstraintsRequest? ended,
        IEnumerable<IConstraintDefinition> definitions,
        IEnumerable<ConstraintDefinitionChange> pending)
    {
        var stored = definitions
            .Where(_ => _ is UniqueConstraintDefinition or ClosesStreamConstraintDefinition && _.AppliesTo(eventSequenceId))
            .DistinctBy(_ => _.Name)
            .ToDictionary(_ => _.Name, ConstraintDefinitionComparison.ComputeRevision);
        var outdated = (ended?.Changes ?? []).Where(change => stored.TryGetValue(change.Name, out var revision) && change.Revision != revision);

        return pending
            .Where(change => stored.ContainsKey(change.Name))
            .Concat(outdated)
            .DistinctBy(_ => _.Name)
            .Select(change => change with { RequiresReindex = true, Revision = stored[change.Name] })
            .ToArray();
    }

    /// <summary>
    /// Check whether a constraint is held, and only by jobs that cannot finish their reindex as they are.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> being reindexed.</param>
    /// <param name="name">The <see cref="ConstraintName"/>.</param>
    /// <param name="outstanding">The outstanding reindex jobs, without those known to have ended.</param>
    /// <returns>True when only stopped jobs, or jobs being removed, hold the constraint; otherwise false.</returns>
    public static bool IsHeldOnlyByJobsThatCannotFinish(EventSequenceId eventSequenceId, ConstraintName name, IEnumerable<JobState> outstanding)
    {
        var holders = outstanding
            .Where(job => job.Request is ReindexConstraintsRequest held && held.EventSequenceId == eventSequenceId && Holds(job, name))
            .ToArray();
        return holders.Length > 0 && !Array.Exists(holders, job => CanFinishReindex(job.Status));
    }

    /// <summary>
    /// Check whether a job with a given status can finish its reindex without anyone resuming it.
    /// </summary>
    /// <param name="status">The <see cref="JobStatus"/>.</param>
    /// <returns>True if it can; otherwise false.</returns>
    public static bool CanFinishReindex(JobStatus status) => status is
        JobStatus.None or JobStatus.PreparingJob or JobStatus.PreparingSteps or JobStatus.StartingSteps or JobStatus.Running;

    /// <summary>
    /// Check whether a job with a given status is stored with everything it needs to be resumed after a stop.
    /// </summary>
    /// <param name="status">The <see cref="JobStatus"/>.</param>
    /// <returns>True if it is; otherwise false.</returns>
    /// <remarks>
    /// A job that stopped while it was still preparing can be removed as dead without ever running.
    /// </remarks>
    public static bool HasFinishedPreparing(JobStatus status) => status is JobStatus.StartingSteps or JobStatus.Running;

    static bool Holds(JobState job, ConstraintName name) =>
        ((ReindexConstraintsRequest)job.Request).Changes.Any(_ => _.Name == name);

    static ConstraintDefinitionRevision? RevisionOf(JobState job, ConstraintName name) =>
        ((ReindexConstraintsRequest)job.Request).Changes.First(_ => _.Name == name).Revision;
}
