// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Log messages for <see cref="Sink"/>.
/// </summary>
/// <remarks>
/// Write exceptions and their error details documents are deliberately not logged: both can echo the document that was
/// being written, which can hold personal data. Error codes and the server's error messages are the diagnostic value.
/// </remarks>
internal static partial class SinkLogging
{
    [LoggerMessage(LogLevel.Information, "Dropped untranslated read-model index '{Name}' from collection '{Collection}'")]
    internal static partial void LegacyIndexDropped(this ILogger<Sink> logger, string collection, string name);

    [LoggerMessage(LogLevel.Warning, "Could not drop untranslated read-model index '{Name}' from collection '{Collection}'")]
    internal static partial void LegacyIndexNotDropped(this ILogger<Sink> logger, string collection, string name, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Bulk window '{PreviousWindow}' for read model '{ReadModel}' was replaced by {Mode} window '{Window}', discarding {QueuedOperationCount} queued operations and {InFlightBatchCount} in-flight write batches; a step that pinned it fails with BulkWindowLost and resumes from its last durable checkpoint")]
    internal static partial void OpenBulkWindowReplaced(this ILogger<Sink> logger, ReadModelIdentifier readModel, Guid previousWindow, Guid window, string mode, int queuedOperationCount, int inFlightBatchCount);

    [LoggerMessage(LogLevel.Warning, "Could not find the time of day format of the container of read model '{ReadModel}' after a refused write ({ErrorType}); the write failure is handled as any other")]
    internal static partial void TimeFormatNotFoundAfterRefusal(this ILogger<Sink> logger, ReadModelIdentifier readModel, string errorType);

    [LoggerMessage(LogLevel.Warning, "Composite-key lookup in collection '{Collection}' has {PartCount} parts and requires a collection scan")]
    internal static partial void CompositeKeyCollectionScan(this ILogger<Sink> logger, string collection, int partCount);

    [LoggerMessage(LogLevel.Error, "Bulk write to collection '{Collection}' for read model '{ReadModel}' failed for partition '{Partition}' at operation {OperationIndex}: error {Code} ({Category}): {ErrorMessage}")]
    internal static partial void BulkWriteErrorOccurred(this ILogger<Sink> logger, string collection, ReadModelIdentifier readModel, string partition, int operationIndex, int code, ServerErrorCategory category, string errorMessage);

    [LoggerMessage(LogLevel.Error, "Bulk write to collection '{Collection}' for read model '{ReadModel}' reported a write concern error {Code} ({CodeName}): {ErrorMessage} - the outcome of {OperationCount} operations is unknown")]
    internal static partial void BulkWriteConcernErrorOccurred(this ILogger<Sink> logger, string collection, ReadModelIdentifier readModel, int code, string codeName, string errorMessage, int operationCount);

    [LoggerMessage(LogLevel.Error, "Read model '{ReadModel}' key '{Key}' (partition '{Partition}'): the changeset touches more than {MaxBatchSize} documents (ReadModels.MaxBatchSize) and collection '{Collection}' holds operations that cannot be split safely: {Operations}. Raise ReadModels.MaxBatchSize and retry the partition")]
    internal static partial void RefusedOversizedChangesetSplit(this ILogger<Sink> logger, ReadModelIdentifier readModel, string key, string partition, string collection, int maxBatchSize, string operations);

    [LoggerMessage(LogLevel.Error, "Read model '{ReadModel}': the claimed changeset touches more than {MaxBatchSize} documents (ReadModels.MaxBatchSize) and collection '{Collection}' holds operations that cannot be split safely: {Operations}. Raise ReadModels.MaxBatchSize and retry the partition")]
    internal static partial void RefusedOversizedClaimedChangesetSplit(this ILogger<Sink> logger, ReadModelIdentifier readModel, string collection, int maxBatchSize, string operations);

    [LoggerMessage(LogLevel.Warning, "Read model '{ReadModel}' collapses event sources onto one document, which can only be written exactly once on a MongoDB replica set or mongos. This server is standalone, so a redelivered event may be applied twice")]
    internal static partial void ExactlyOnceNeedsTransactions(this ILogger<Sink> logger, ReadModelIdentifier readModel);

    [LoggerMessage(LogLevel.Error, "Shutdown bulk write to collection '{Collection}' for read model '{ReadModel}' failed with {ErrorType}; the outcome of {FailedPartitionCount} partitions is unknown")]
    internal static partial void ShutdownBulkWriteOutcomeUnknown(this ILogger<Sink> logger, string collection, ReadModelIdentifier readModel, string errorType, int failedPartitionCount);

    [LoggerMessage(LogLevel.Debug, "Primary collection '{PrimaryCollection}' for read model '{ReadModel}' is missing while promoting collection '{PromotingCollection}' exists; a primary lookup cannot currently return a reliable answer")]
    internal static partial void PrimaryReadDuringPromotion(this ILogger<Sink> logger, ReadModelIdentifier readModel, string primaryCollection, string promotingCollection);

    [LoggerMessage(LogLevel.Warning, "Primary lookup in collection '{PrimaryCollection}' for read model '{ReadModel}' gave up after {AttemptCount} attempts; promotion through collection '{PromotingCollection}' may have been interrupted")]
    internal static partial void PrimaryReadAttemptsExhausted(this ILogger<Sink> logger, ReadModelIdentifier readModel, string primaryCollection, string promotingCollection, int attemptCount);

    [LoggerMessage(LogLevel.Warning, "Replay of read model '{ReadModel}' ended with {FailedPartitionCount} failed partitions in its final flush; the rebuilt collection is promoted and the failed partitions are recorded for retry")]
    internal static partial void EndingReplayWithFailedPartitions(this ILogger<Sink> logger, ReadModelIdentifier readModel, int failedPartitionCount);

    [LoggerMessage(LogLevel.Warning, "The final flush of the replay of read model '{ReadModel}' failed; the sink leaves replay mode without promoting the rebuilt collection")]
    internal static partial void AbandoningReplayAfterFailedFlush(this ILogger<Sink> logger, ReadModelIdentifier readModel);

    [LoggerMessage(LogLevel.Error, "Leaving the replay of read model '{ReadModel}' flushed what it held back with {FailedPartitionCount} failed partitions, {UnknownOutcomeCount} of them with an unknown outcome; nothing records them for retry")]
    internal static partial void LeavingReplayWithFailedPartitions(this ILogger<Sink> logger, ReadModelIdentifier readModel, int failedPartitionCount, int unknownOutcomeCount);

    [LoggerMessage(LogLevel.Warning, "The claim capacity for read model '{ReadModel}' was reached; this write is not claimed")]
    internal static partial void ClaimCapacityReached(this ILogger<Sink> logger, ReadModelIdentifier readModel);

    [LoggerMessage(LogLevel.Warning, "Stale claims on read model '{ReadModel}' could not be removed")]
    internal static partial void ClaimCleanupFailed(this ILogger<Sink> logger, ReadModelIdentifier readModel);
}
