// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Looks up outstanding generation backfills for an event type.
/// </summary>
internal static class OutstandingGenerationBackfills
{
    /// <summary>
    /// Gets outstanding generation backfills, preserving lookup failures. Do not use
    /// the jobs manager's GetJobs here, because it turns lookup failures into empty results.
    /// </summary>
    /// <param name="jobStorage">The namespace's job storage.</param>
    /// <param name="eventTypeId">The type being backfilled.</param>
    /// <returns>The matching jobs or the lookup failure.</returns>
    internal static async Task<Catch<IImmutableList<JobState>>> GetOutstandingGenerationBackfills(this IJobStorage jobStorage, EventTypeId eventTypeId)
    {
        var lookup = await jobStorage.GetOutstandingJobs();
        return lookup.Match<Catch<IImmutableList<JobState>>>(
            jobs => jobs.Where(job =>
                (job.Request is BackfillEventTypeGenerationsRequest backfill && backfill.EventTypeId == eventTypeId) ||
                (job.Request is MigrateExistingEventsForTypeRequest legacy && legacy.EventTypeId == eventTypeId)).ToImmutableList(),
            exception => exception);
    }

    /// <summary>
    /// Gets outstanding backfills that can still cover new generations, preserving lookup failures.
    /// </summary>
    /// <param name="storage">The namespace's storage.</param>
    /// <param name="eventTypeId">The type being backfilled.</param>
    /// <returns>The open jobs or the lookup failure.</returns>
    internal static async Task<Catch<IImmutableList<JobState>>> GetOpenGenerationBackfills(this IEventStoreNamespaceStorage storage, EventTypeId eventTypeId)
    {
        try
        {
            var outstanding = await storage.Jobs.GetOutstandingGenerationBackfills(eventTypeId);
            outstanding.RethrowError();
            var open = ImmutableList.CreateBuilder<JobState>();
            foreach (var job in outstanding.GetResult().Where(job => job.Status != JobStatus.Removing))
            {
                if (await HasOpenScan(storage.JobSteps, job.Id))
                {
                    open.Add(job);
                }
            }

            return open.ToImmutable();
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    static bool CanScan(JobStepState step) => step.Status is not (
        JobStepStatus.Failed or JobStepStatus.CompletedWithFailure or JobStepStatus.CompletedSuccessfully or JobStepStatus.Removing or JobStepStatus.Unreachable);

    static async Task<bool> HasOpenScan(IJobStepStorage storage, JobId jobId)
    {
        var steps = await storage.GetForJob(jobId);
        steps.RethrowError();
        foreach (var step in steps.GetResult())
        {
            if (CanScan(step) && await IsScanOpen(storage, jobId, step))
            {
                return true;
            }
        }

        // A completed step can be removed before the job itself stops being outstanding.
        return false;
    }

    static async Task<bool> IsScanOpen(IJobStepStorage storage, JobId jobId, JobStepState step)
    {
        switch (step)
        {
            case BackfillEventTypeGenerationsStepState backfill:
                return !backfill.ScanClosed;
            case MigrateExistingEventsForTypeStepState legacy:
                return !legacy.ScanClosed;
        }

        // SQL lists base states; use the stored grain interface to recover the concrete state.
        var stepType = step.GetType() == typeof(JobStepState) ? Type.GetType(step.Type.Value) : null;
        if (stepType == typeof(IBackfillEventTypeGenerationsStep))
        {
            var backfillState = await ReadStep<BackfillEventTypeGenerationsStepState>(storage, jobId, step.Id.JobStepId);
            return CanScan(backfillState) && !backfillState.ScanClosed;
        }

        if (stepType == typeof(IMigrateExistingEventsForTypeStep))
        {
            var legacyState = await ReadStep<MigrateExistingEventsForTypeStepState>(storage, jobId, step.Id.JobStepId);
            return CanScan(legacyState) && !legacyState.ScanClosed;
        }

        return false;
    }

    static async Task<TState> ReadStep<TState>(IJobStepStorage storage, JobId jobId, JobStepId stepId)
        where TState : JobStepState
    {
        var persisted = await storage.Read<TState>(jobId, stepId);
        persisted.RethrowError();
        return persisted.TryGetResult(out var state)
            ? state
            : throw new InvalidOperationException($"Could not read the scan state for generation backfill step {stepId} of job {jobId}.");
    }
}
