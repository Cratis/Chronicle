// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Records failed writes from the final projection bulk flush just as failures during ApplyChanges are recorded.
/// </summary>
internal static class ProjectionBulkFailures
{
    /// <summary>
    /// Registers each failed partition with its observer before finalization can report a successful outcome.
    /// </summary>
    /// <param name="grainFactory">The grain factory used to find the observer.</param>
    /// <param name="observerDetails">The observer whose bulk write failed.</param>
    /// <param name="failedPartitions">The failed partitions from the sink.</param>
    /// <param name="returnFailures">Returns the failures to their writer if the report did not complete.</param>
    /// <param name="cancellationToken">The deadline for waiting for the observer.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task Record(
        IGrainFactory grainFactory,
        ObserverDetails observerDetails,
        IEnumerable<SinkFailedPartition> failedPartitions,
        Action<IEnumerable<SinkFailedPartition>>? returnFailures = null,
        CancellationToken cancellationToken = default)
    {
        var failures = failedPartitions.ToArray();
        if (failures.Length == 0)
        {
            return;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var observer = grainFactory.GetGrain<IObserver>(observerDetails.Key);
            if (failures.Length == 1)
            {
                var failure = failures[0];
                await ReportPartitionFailure(observer, failure, MessageFor(failure))
                    .WaitAsync(cancellationToken);
            }
            else
            {
                await observer.PartitionsFailed(failures).WaitAsync(cancellationToken);
            }
        }
        catch
        {
            // The RPC may have accepted a prefix (or even all) before it threw. There is no partial acknowledgement.
            returnFailures?.Invoke(failures);
            throw;
        }
    }

    /// <summary>
    /// Reports a sink failure as handling, carrying its refusal-only marker when set.
    /// </summary>
    /// <param name="observer">The observer to notify.</param>
    /// <param name="failure">The failed partition from the sink.</param>
    /// <param name="message">The failure message to record.</param>
    /// <returns>Awaitable task.</returns>
    internal static Task ReportPartitionFailure(IObserver observer, SinkFailedPartition failure, string message) =>
        failure.IsRefusalOnly
            ? observer.PartitionFailed(
                failure.EventSourceId,
                failure.EventSequenceNumber,
                [message],
                string.Empty,
                FailureKind.Handling,
                null,
                null,
                new PartitionFailureContext { IsRefusalOnly = true })
            : observer.PartitionFailed(failure.EventSourceId, failure.EventSequenceNumber, [message], string.Empty, FailureKind.Handling);

    /// <summary>
    /// Describes a failed partition for its failure record, including the reason the sink gave when it gave one.
    /// </summary>
    /// <param name="failedPartition">The failed partition from the sink.</param>
    /// <returns>The message to record.</returns>
    internal static string MessageFor(SinkFailedPartition failedPartition) =>
        string.IsNullOrEmpty(failedPartition.Reason)
            ? $"Bulk operation failed for partition {failedPartition.EventSourceId}"
            : $"Bulk operation failed for partition {failedPartition.EventSourceId}: {failedPartition.Reason}";
}
