// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents a job for reindexing changed constraint indexes.
/// </summary>
public class ReindexConstraints : Job<ReindexConstraintsRequest, JobState>, IReindexConstraints
{
    /// <inheritdoc/>
    /// <remarks>A waiter may first query the job after it has already finished.</remarks>
    protected override bool KeepAfterCompleted => true;

    /// <inheritdoc/>
    protected override Task<IImmutableList<JobStepDetails>> PrepareSteps(ReindexConstraintsRequest request) =>
        Task.FromResult<IImmutableList<JobStepDetails>>(
            request.Changes.Count == 0
                ? []
                : [CreateStep<IReindexConstraintsStep>(request)]);

    /// <inheritdoc/>
    protected override Task OnFailedToPrepare()
    {
        JobFailures.FailedToPrepare(ServiceProvider, "reindex_constraints");
        return base.OnFailedToPrepare();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Admission learns that the job ended, so it can start what it deferred. The hook runs again after a resume, and it
    /// must never throw: a throwing hook marks the job as failed.
    /// </remarks>
    protected override async Task OnAllStepsCompleted()
    {
        JobFailures.Completed(ServiceProvider, "reindex_constraints", State.Progress);
        try
        {
            var key = new EventSequenceKey(Request.EventSequenceId, JobKey.Scope, JobKey.Namespace);
            await GrainFactory.GetGrain<IConstraintReindexAdmission>(key).JobEnded(JobId, Request);
        }
        catch (Exception ex)
        {
            ServiceProvider.GetService<ILogger<ReindexConstraints>>()?.FailedReportingReindexEnded(JobId.Value, ex);
        }

        await base.OnAllStepsCompleted();
    }

    /// <inheritdoc/>
    protected override JobDetails GetJobDetails() => $"Reindex constraints for {Request.EventSequenceId}";

    /// <inheritdoc/>
    protected override Task<bool> CanResume() => Task.FromResult(true);
}
