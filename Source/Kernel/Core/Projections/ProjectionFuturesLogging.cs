// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Holds log messages for <see cref="ProjectionFutures"/>. A failure is logged by its type only, because its message can name the subject.
/// </summary>
internal static partial class ProjectionFuturesLogging
{
    [LoggerMessage(LogLevel.Warning, "Parked future {FutureId} at sequence number {SequenceNumber}: {Reason}")]
    internal static partial void ParkedFuture(this ILogger<ProjectionFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ParkReason reason);

    [LoggerMessage(LogLevel.Information, "Removed future {FutureId} at sequence number {SequenceNumber} because its event was redacted")]
    internal static partial void RemovedRedactedFuture(this ILogger<ProjectionFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Information, "Re-admitted future {FutureId} at sequence number {SequenceNumber}: {Source}")]
    internal static partial void ReadmittedFuture(this ILogger<ProjectionFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ReadmitSource source);

    [LoggerMessage(LogLevel.Warning, "Could not examine the event of future {FutureId} at sequence number {SequenceNumber} ({FailureType}). The future is unchanged")]
    internal static partial void FailedExaminingFuture(this ILogger<ProjectionFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, string failureType);

    [LoggerMessage(LogLevel.Warning, "Could not write the parking state of future {FutureId} at sequence number {SequenceNumber} ({FailureType})")]
    internal static partial void FailedWritingParkingState(this ILogger<ProjectionFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, string failureType);

    [LoggerMessage(LogLevel.Warning, "Could not read the futures again ({FailureType}). The next activation reads them")]
    internal static partial void FailedReconcilingFutures(this ILogger<ProjectionFutures> logger, string failureType);

    [LoggerMessage(LogLevel.Information, "Removed the content of parked future {FutureId} at sequence number {SequenceNumber} because its subject was erased")]
    internal static partial void StrippedErasedFuture(this ILogger<ProjectionFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Could not read the parked futures to check for erased subjects ({FailureType}). The check is tried again until it can read them")]
    internal static partial void FailedCheckingErasure(this ILogger<ProjectionFutures> logger, string failureType);

    [LoggerMessage(LogLevel.Warning, "Failed to remove future {FutureId} at sequence number {SequenceNumber} for projection {ProjectionId}; it is from an event sequence the projection no longer reads ({FailureType})")]
    internal static partial void FailedToRemoveFutureFromPreviousSequence(this ILogger<ProjectionFutures> logger, string failureType, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ProjectionId projectionId);

    /// <summary>
    /// Starts a logging scope that names the projection the futures belong to.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="key">The key of the projection's futures.</param>
    /// <returns>The scope.</returns>
    internal static IDisposable? BeginParkingScope(this ILogger<ProjectionFutures> logger, ProjectionFuturesKey key) =>
        logger.BeginScope(new { key.EventStore, key.Namespace, key.ProjectionId });
}
