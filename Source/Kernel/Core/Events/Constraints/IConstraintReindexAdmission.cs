// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Defines the single point of admission for constraint reindex jobs of one event sequence in one namespace.
/// </summary>
/// <remarks>
/// The key is an <see cref="Concepts.EventSequences.EventSequenceKey"/>. The grain must stay non-reentrant: that is
/// what keeps two requests from each starting a job for the same constraint. It never calls a job grain.
/// </remarks>
[Version(1)]
public interface IConstraintReindexAdmission : IGrainWithStringKey
{
    /// <summary>
    /// Request a reindex, so that no constraint ever has two active reindex jobs.
    /// </summary>
    /// <param name="request">The <see cref="ReindexConstraintsRequest"/>.</param>
    /// <returns>The started, reused or blocking job identifier, or the reason admission was refused.</returns>
    /// <remarks>
    /// Constraints a running job holds with another definition revision are deferred until that job ends.
    /// </remarks>
    Task<Result<JobId, string>> Request(ReindexConstraintsRequest request);

    /// <summary>
    /// Request a reindex as <see cref="Request"/> does, and tell which constraints are only waiting for one.
    /// </summary>
    /// <param name="request">The <see cref="ReindexConstraintsRequest"/>.</param>
    /// <returns>What became of the constraints, or the reason none of them could be admitted.</returns>
    /// <remarks>
    /// Call it only while <see cref="Releases.ConstraintReindexObligationsFloor"/> is reached; an earlier release does not have it.
    /// </remarks>
    Task<Result<ConstraintReindexAdmitted, string>> Admit(ReindexConstraintsRequest request);

    /// <summary>
    /// Report that a reindex job has ended, starting whatever it leaves to be rebuilt.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the ended job.</param>
    /// <param name="request">The <see cref="ReindexConstraintsRequest"/> of the ended job.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// One-way, because a job can end while this grain is waiting for that same job to start; a call the job waited
    /// for would deadlock.
    /// </remarks>
    [OneWay]
    Task JobEnded(JobId jobId, ReindexConstraintsRequest request);
}
