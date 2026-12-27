// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Defines a system that can handle replay for a specific observer.
/// </summary>
public interface ICanHandleReplayForObserver
{
    /// <summary>
    /// Represents an error that can occur.
    /// </summary>
    public enum Error
    {
        /// <summary>
        /// Unknown error occurred.
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// Handler cannot handle for the observer.
        /// </summary>
        CannotHandle = 1,

        /// <summary>
        /// Handler could not get replay context.
        /// </summary>
        CouldNotGetReplayContext = 2,

        /// <summary>
        /// The projection for the observer does not exist.
        /// </summary>
        ProjectionNotFound = 3,

        /// <summary>
        /// The handler failed with an exception; the exception is logged by the kernel.
        /// </summary>
        Failed = 4,
    }

    /// <summary>
    /// Begin replay for a specific observer.
    /// </summary>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> BeginReplayFor(ObserverDetails observerDetails);

    /// <summary>
    /// Resume replay for a specific observer.
    /// </summary>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> ResumeReplayFor(ObserverDetails observerDetails);

    /// <summary>
    /// End replay for a specific observer.
    /// </summary>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> EndReplayFor(ObserverDetails observerDetails);

    /// <summary>
    /// Ends this silo's bulk window at shutdown without promoting a replay.
    /// </summary>
    /// <param name="observerDetails">The observer whose window is open.</param>
    /// <param name="cancellationToken">The shared stop deadline.</param>
    /// <returns>Failed partitions, including unknown write outcomes.</returns>
    Task<IEnumerable<FailedPartition>> EndBulkFor(ObserverDetails observerDetails, CancellationToken cancellationToken) =>
        Task.FromResult<IEnumerable<FailedPartition>>([]);

    /// <summary>Ends the window and retains the writer to return any failures whose report did not complete.</summary>
    /// <param name="observerDetails">The observer whose window is open.</param>
    /// <param name="cancellationToken">The shared stop deadline.</param>
    /// <returns>The failed partitions and their optional return operation.</returns>
    async Task<(IEnumerable<FailedPartition> Failures, Action<IEnumerable<FailedPartition>>? ReturnFailures)> DrainBulkFor(ObserverDetails observerDetails, CancellationToken cancellationToken) =>
        (await EndBulkFor(observerDetails, cancellationToken), null);

    /// <summary>
    /// Drain buffered writes for a progress checkpoint without closing the replay's bulk window.
    /// </summary>
    /// <param name="observerDetails">The observer to flush.</param>
    /// <returns>The open window and its buffered write failures.</returns>
    Task<BulkFlushResult> FlushFor(ObserverDetails observerDetails) => Task.FromResult(new BulkFlushResult(null, []));

    /// <summary>
    /// Write everything held back for a replay of a specific observer, without ending the replay.
    /// </summary>
    /// <remarks>
    /// Every silo ending a replay is asked to flush before any silo is asked to end it, because ending it can make
    /// the rebuilt state the live one. A silo that ended a replay while another still held back writes for it would
    /// promote an incomplete result, and those writes would then land in a replay container nothing reads.
    /// </remarks>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> FlushReplayFor(ObserverDetails observerDetails) =>
        Task.FromResult(Result.Failed(Error.CannotHandle));

    /// <summary>
    /// Abandon a replay of a specific observer, leaving the read model as it was before the replay started.
    /// </summary>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> AbandonReplayFor(ObserverDetails observerDetails) =>
        Task.FromResult(Result.Failed(Error.CannotHandle));

    /// <summary>
    /// Abandon the job's replay context and, only if it owns the local window, leave replay mode on this silo.
    /// </summary>
    /// <param name="observerDetails">The observer and replay job.</param>
    /// <param name="mayCloseLocalReplay">Whether the job owns the silo-local window.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> AbandonReplayFor(ObserverDetails observerDetails, bool mayCloseLocalReplay) =>
        mayCloseLocalReplay ? AbandonReplayFor(observerDetails) : Task.FromResult(Result.Failed(Error.CannotHandle));

    /// <summary>
    /// Begin replay for a specific partition of an observer.
    /// </summary>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <param name="partition">The <see cref="Key"/> for the partition being replayed.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> BeginReplayPartitionFor(ObserverDetails observerDetails, Key partition);

    /// <summary>
    /// End replay for a specific partition of an observer.
    /// </summary>
    /// <param name="observerDetails">The <see cref="ObserverDetails"/> for the observer.</param>
    /// <param name="partition">The <see cref="Key"/> for the partition that was replayed.</param>
    /// <returns>Awaitable task.</returns>
    Task<Result<Error>> EndReplayPartitionFor(ObserverDetails observerDetails, Key partition);
}
