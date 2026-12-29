// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Builds stopped retry jobs, as Cratis.Choreography lists them: a job that reached its steps has a status change for it.
/// </summary>
public static class stopped_retry_jobs
{
    /// <summary>
    /// Builds a stopped retry job that was stopped before it was prepared, so Cratis.Choreography refuses to resume it.
    /// </summary>
    /// <param name="observerKey">The observer the job belongs to.</param>
    /// <param name="partition">The partition the job retries.</param>
    /// <param name="episodeId">The optional failure episode that owns the job.</param>
    /// <param name="recoveryToken">The optional token of the retry start the job was created for.</param>
    /// <returns>The <see cref="JobState"/>.</returns>
    public static JobState NeverPrepared(ObserverKey observerKey, Key partition, FailedPartitionId? episodeId = null, Guid? recoveryToken = null) => new()
    {
        Id = JobId.New(),
        Status = JobStatus.Stopped,
        Request = RequestFor(observerKey, partition, episodeId, recoveryToken)
    };

    /// <summary>
    /// Builds a stopped retry job that had reached its steps before it was stopped.
    /// </summary>
    /// <param name="observerKey">The observer the job belongs to.</param>
    /// <param name="partition">The partition the job retries.</param>
    /// <param name="episodeId">The optional failure episode that owns the job.</param>
    /// <param name="recoveryToken">The optional token of the retry start the job was created for.</param>
    /// <returns>The <see cref="JobState"/>.</returns>
    public static JobState Prepared(ObserverKey observerKey, Key partition, FailedPartitionId? episodeId = null, Guid? recoveryToken = null) => new()
    {
        Id = JobId.New(),
        Status = JobStatus.Stopped,
        Request = RequestFor(observerKey, partition, episodeId, recoveryToken),
        StatusChanges = [new JobStatusChanged { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }]
    };

    static RetryFailedPartitionRequest RequestFor(ObserverKey observerKey, Key partition, FailedPartitionId? episodeId, Guid? recoveryToken) =>
        new(observerKey, ObserverType.Reactor, partition, EventSequenceNumber.First, []) { EpisodeId = episodeId, RecoveryToken = recoveryToken };
}
