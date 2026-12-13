// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Observation;

/// <summary>
/// Defines the contract for working with observers.
/// </summary>
[Service]
public interface IObservers
{
    /// <summary>
    /// Rewind an observer.
    /// </summary>
    /// <param name="command">The replay command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="ReplayResponse"/> containing the identifier of the replay job that was started or resumed.</returns>
    [Operation]
    Task<ReplayResponse> Replay(Replay command, CallContext context = default);

    /// <summary>
    /// Rewind a partition for an observer.
    /// </summary>
    /// <param name="command">The replay command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    [Operation]
    Task ReplayPartition(ReplayPartition command, CallContext context = default);

    /// <summary>
    /// Fast forward an observer to the tail of its event sequence, skipping everything it has not yet handled.
    /// </summary>
    /// <param name="command">The fast forward command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="FastForwardResponse"/> describing what happened.</returns>
    [Operation]
    Task<FastForwardResponse> FastForward(FastForward command, CallContext context = default);

    /// <summary>
    /// Retry a failed partition for an observer.
    /// </summary>
    /// <param name="command">The retry command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="RetryPartitionResponse"/> describing what happened.</returns>
    [Operation]
    Task<RetryPartitionResponse> RetryPartition(RetryPartition command, CallContext context = default);

    /// <summary>
    /// Clear the quarantine of a single failed partition, reset its retry budget and optionally retry it.
    /// </summary>
    /// <param name="command">The clear partition quarantine command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="ClearPartitionQuarantineResponse"/> describing what happened.</returns>
    /// <remarks>
    /// The attempt history of the partition is kept. Every refusal has its own outcome rather than succeeding silently.
    /// </remarks>
    [Operation]
    Task<ClearPartitionQuarantineResponse> ClearPartitionQuarantine(ClearPartitionQuarantine command, CallContext context = default);

    /// <summary>
    /// Clear quarantine for an observer.
    /// </summary>
    /// <param name="command">The clear quarantine command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    [Operation]
    Task ClearObserverQuarantine(ClearObserverQuarantine command, CallContext context = default);

    /// <summary>
    /// Clear all failed partition records for an observer.
    /// </summary>
    /// <param name="command">The clear failed partitions command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Gives an operator a supported way to recover a wedged observer whose partitions are individually
    /// quarantined, or whose failure records are otherwise blocking progress, without direct storage surgery.
    /// </remarks>
    [Operation]
    Task ClearFailedPartitions(ClearFailedPartitions command, CallContext context = default);

    /// <summary>
    /// Retry every failed partition of an observer through bounded per-partition jobs.
    /// </summary>
    /// <param name="command">The retry failed partitions command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="RetryFailedPartitionsResponse"/> telling how many partitions were failed.</returns>
    /// <remarks>
    /// Recovery is started a bounded batch of partitions at a time, so retrying many of them never overwhelms the
    /// observer. Quarantined partitions are not retried.
    /// </remarks>
    [Operation]
    Task<RetryFailedPartitionsResponse> RetryFailedPartitions(RetryFailedPartitions command, CallContext context = default);

    /// <summary>
    /// Remove an observer and everything keyed to it.
    /// </summary>
    /// <param name="command">The remove command.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="RemoveObserverResponse"/> describing what happened.</returns>
    /// <remarks>
    /// For the observer whose declaring code is gone - a deleted read model and its projection, a removed reactor -
    /// whose records would otherwise stay in the store forever. Removal covers the whole event store and refuses while
    /// the observer is running or a client is still subscribed to it in any namespace, so only an observer no client
    /// is reporting can be removed. Sink containers and read model data are deliberately left untouched.
    /// </remarks>
    [Operation]
    Task<RemoveObserverResponse> RemoveObserver(RemoveObserver command, CallContext context = default);

    /// <summary>
    /// Get the current details of an observer.
    /// </summary>
    /// <param name="request">The <see cref="GetObserverInformationRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>The <see cref="ObserverInformation"/>.</returns>
    Task<ObserverInformation> GetObserverInformation(GetObserverInformationRequest request, CallContext context = default);

    /// <summary>
    /// Get the connected clients an observer's subscription delivers events to. Only client-owned
    /// observers have connected clients; for kernel-owned observers the result is empty.
    /// </summary>
    /// <param name="request">The <see cref="GetConnectedClientsForObserverRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A collection of <see cref="Clients.ConnectedClient"/>.</returns>
    [Operation]
    Task<IEnumerable<Clients.ConnectedClient>> GetConnectedClientsForObserver(GetConnectedClientsForObserverRequest request, CallContext context = default);

    /// <summary>
    /// Get all observers.
    /// </summary>
    /// <param name="request">The <see cref="AllObserversRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A collection of <see cref="ObserverInformation"/>.</returns>
    [Operation]
    Task<IEnumerable<ObserverInformation>> GetObservers(AllObserversRequest request, CallContext context = default);

    /// <summary>
    /// Observe all observers.
    /// </summary>
    /// <param name="request">The <see cref="AllObserversRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>An observable of a collection of <see cref="ObserverInformation"/>.</returns>
    [Operation]
    IObservable<IEnumerable<ObserverInformation>> ObserveObservers(AllObserversRequest request, CallContext context = default);

    /// <summary>
    /// Waits for all affected observers to complete for a specific append tail sequence number.
    /// </summary>
    /// <param name="request">The <see cref="WaitForObserverCompletionRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="WaitForObserverCompletionResponse"/> describing completion and failures.</returns>
    /// <remarks>
    /// The wait is bounded by the cancellation token on <paramref name="context"/>.
    /// </remarks>
    Task<WaitForObserverCompletionResponse> WaitForCompletion(WaitForObserverCompletionRequest request, CallContext context = default);

    /// <summary>
    /// Waits for the given observers to have handled every event of the types they observe, up to the event sequence as it is at the time of the call.
    /// </summary>
    /// <param name="request">The <see cref="WaitForObserversCaughtUpRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="WaitForObserverCompletionResponse"/> describing completion, failures and the observers still outstanding.</returns>
    /// <remarks>
    /// An observer with no event newer than the last one it handled, among its own event types, is caught up even when the
    /// event sequence tail is higher. Only the listed observers are waited for. A zero timeout waits without a time limit.
    /// </remarks>
    Task<WaitForObserverCompletionResponse> WaitForCaughtUp(WaitForObserversCaughtUpRequest request, CallContext context = default);

    /// <summary>
    /// Get all replayable observers for specific event types.
    /// </summary>
    /// <param name="request">The <see cref="GetReplayableObserversForEventTypesRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A collection of <see cref="ObserverInformation"/> for observers that support replay and observe the given event types.</returns>
    [Operation]
    Task<IEnumerable<ObserverInformation>> GetReplayableObserversForEventTypes(GetReplayableObserversForEventTypesRequest request, CallContext context = default);
}
