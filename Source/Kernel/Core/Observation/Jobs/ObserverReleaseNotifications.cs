// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Tells an observer that a job's work is over, carrying the ownership epoch the job was started under.
/// </summary>
/// <remarks>
/// The observer ignores a report whose epoch is no longer its claim's, so a stale job cannot release the claim of the
/// newer job that superseded it. Replay completions, full replay refusals and preparation failures always carry the job id,
/// even when the request carries no epoch. Jobs on older silos report them through the earlier methods, which the observer still serves.
/// Other reports without an epoch use the methods that predate epochs.
/// </remarks>
public static class ObserverReleaseNotifications
{
    /// <summary>
    /// Reports that a partition catch-up was caught up.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="partition">The partition that has caught up.</param>
    /// <param name="lastHandled">The last handled event.</param>
    /// <param name="lastScanned">The last event read, or unavailable when the catch-up did not complete.</param>
    /// <returns>Awaitable task.</returns>
    public static Task PartitionCaughtUp(this IObserver observer, IObserverJobRequest request, Key partition, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned) =>
        request.OwnershipEpoch is null
            ? observer.PartitionCaughtUp(partition, lastHandled, lastScanned)
            : observer.PartitionCaughtUp(partition, lastHandled, lastScanned, request.OwnershipEpoch);

    /// <summary>
    /// Reports that a partition replay finished.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="partition">The partition being replayed.</param>
    /// <param name="lastHandled">The last handled event.</param>
    /// <param name="lastScanned">The last event read.</param>
    /// <param name="replayedEventTypes">The event types included in the replay.</param>
    /// <param name="jobId">The partition replay job reporting completion.</param>
    /// <returns>Awaitable task.</returns>
    public static Task PartitionReplayed(this IObserver observer, IObserverJobRequest request, Key partition, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned, EventType[] replayedEventTypes, JobId jobId) =>
        observer.PartitionReplayed(partition, lastHandled, lastScanned, replayedEventTypes, request.OwnershipEpoch, jobId);

    /// <summary>
    /// Releases a refused partition replay.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="partition">The partition whose replay was refused.</param>
    /// <param name="heldBackFrom">The first held-back position.</param>
    /// <returns>Awaitable task.</returns>
    public static Task ReleaseRefusedPartitionReplay(this IObserver observer, IObserverJobRequest request, Key partition, EventSequenceNumber heldBackFrom) =>
        request.OwnershipEpoch is null
            ? observer.ReleaseRefusedPartitionReplay(partition, heldBackFrom)
            : observer.ReleaseRefusedPartitionReplay(partition, heldBackFrom, request.OwnershipEpoch);

    /// <summary>
    /// Reports that a replay finished without proving complete coverage.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="lastHandled">The last handled event.</param>
    /// <param name="jobId">The replay job reporting completion.</param>
    /// <returns>Awaitable task.</returns>
    public static Task Replayed(this IObserver observer, IObserverJobRequest request, EventSequenceNumber lastHandled, JobId jobId) =>
        observer.Replayed(lastHandled, request.OwnershipEpoch, jobId);

    /// <summary>
    /// Reports that a replay completed successfully.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="lastHandled">The last handled event.</param>
    /// <param name="replayedPartitions">Partitions and their successfully handled sequence numbers.</param>
    /// <param name="replayedEventTypes">The event types read during the replay.</param>
    /// <param name="replayStartedAt">The time before replay steps were prepared.</param>
    /// <param name="jobId">The replay job reporting completion.</param>
    /// <returns>Awaitable task.</returns>
    public static Task ReplayedSuccessfullySince(this IObserver observer, IObserverJobRequest request, EventSequenceNumber lastHandled, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt, JobId jobId) =>
        observer.ReplayedSuccessfullySince(lastHandled, replayedPartitions, replayedEventTypes, replayStartedAt, request.OwnershipEpoch, jobId);

    /// <summary>
    /// Releases a refused full replay.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="jobId">The replay job reporting the refusal.</param>
    /// <returns>Awaitable task.</returns>
    public static Task ReleaseRefusedReplay(this IObserver observer, IObserverJobRequest request, JobId jobId) =>
        observer.ReleaseRefusedReplay(request.OwnershipEpoch, jobId);

    /// <summary>
    /// Reports that a replay was cancelled because its job was removed.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="jobId">The replay job reporting the cancellation.</param>
    /// <returns>Awaitable task.</returns>
    public static Task ReplayCancelled(this IObserver observer, IObserverJobRequest request, JobId jobId) =>
        observer.ReplayCancelled(request.OwnershipEpoch, jobId);

    /// <summary>
    /// Reports that a replay could not prepare its steps.
    /// </summary>
    /// <param name="observer">The <see cref="IObserver"/> to report to.</param>
    /// <param name="request">The <see cref="IObserverJobRequest"/> the job runs.</param>
    /// <param name="jobId">The replay job reporting the preparation failure.</param>
    /// <returns>Awaitable task.</returns>
    public static Task ReplayStepsCouldNotBePrepared(this IObserver observer, IObserverJobRequest request, JobId jobId) =>
        observer.ReplayStepsCouldNotBePrepared(request.OwnershipEpoch, jobId);
}
