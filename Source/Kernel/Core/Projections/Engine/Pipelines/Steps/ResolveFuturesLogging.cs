// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

internal static partial class ResolveFuturesLogging
{
    /// <summary>Starts a scope for the projection processing the futures.</summary>
    /// <param name="logger">The step logger.</param>
    /// <param name="context">The event context carrying the store and namespace.</param>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>The active scope, if supported by the logger.</returns>
    internal static IDisposable? BeginFuturesScope(this ILogger logger, EventContext context, ProjectionId projectionId) =>
        logger.BeginScope(new { context.EventStore, context.Namespace, ProjectionId = projectionId });

    [LoggerMessage(LogLevel.Warning, "HandleEvent step not set for ResolveFutures step - cannot resolve pending futures")]
    internal static partial void HandleEventStepNotSet(this ILogger<ResolveFutures> logger);

    [LoggerMessage(LogLevel.Debug, "Found {Count} pending futures for projection {ProjectionId}")]
    internal static partial void FoundPendingFutures(this ILogger<ResolveFutures> logger, int count, ProjectionId projectionId);

    [LoggerMessage(LogLevel.Warning, "Change-stamped futures read is not available; reading the full futures list instead ({FailureType})")]
    internal static partial void ChangeStampedReadUnsupported(this ILogger<ResolveFutures> logger, string failureType);

    [LoggerMessage(LogLevel.Debug, "Resolved future {FutureId} for projection {ProjectionId}")]
    internal static partial void ResolvedFuture(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId, ProjectionId projectionId);

    [LoggerMessage(LogLevel.Warning, "Failed to resolve future {FutureId} at sequence number {SequenceNumber} for projection {ProjectionId} ({FailureType})")]
    internal static partial void FailedToResolveFuture(this ILogger<ResolveFutures> logger, string failureType, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ProjectionId projectionId);

    [LoggerMessage(LogLevel.Debug, "Future {FutureId} at sequence number {SequenceNumber} for projection {ProjectionId} is still unresolved ({FailureType})")]
    internal static partial void FutureStillUnresolved(this ILogger<ResolveFutures> logger, string failureType, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ProjectionId projectionId);

    [LoggerMessage(LogLevel.Debug, "Checking if parent exists in current state for future {FutureId}")]
    internal static partial void CheckingParentInCurrentState(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId);

    [LoggerMessage(LogLevel.Debug, "Parent does not exist in current state for future {FutureId}, skipping")]
    internal static partial void ParentNotInCurrentState(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId);

    [LoggerMessage(LogLevel.Debug, "Parent exists in current state for future {FutureId}, resolving key")]
    internal static partial void ParentExistsInCurrentState(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId);

    [LoggerMessage(LogLevel.Debug, "Key resolution deferred for future {FutureId}")]
    internal static partial void KeyResolutionDeferred(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId);

    [LoggerMessage(LogLevel.Debug, "Resolved key for future {FutureId}, calling OnNext")]
    internal static partial void ResolvedKeyCallingOnNext(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId);

    [LoggerMessage(LogLevel.Information, "Removed future {FutureId} because its event was redacted or a routing value was erased")]
    internal static partial void RemovedGoneFuture(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId);

    [LoggerMessage(LogLevel.Warning, "Could not report future {FutureId} at sequence number {SequenceNumber} for projection {ProjectionId} for parking ({FailureType}). It stays pending and is reported again later")]
    internal static partial void FailedReportingFuture(this ILogger<ResolveFutures> logger, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ProjectionId projectionId, string failureType);

    [LoggerMessage(LogLevel.Warning, "Could not check whether futures were made pending again for projection {ProjectionId} ({FailureType}). A later event tries again")]
    internal static partial void FailedCheckingForReadmittedFutures(this ILogger<ResolveFutures> logger, ProjectionId projectionId, string failureType);

    [LoggerMessage(LogLevel.Debug, "Found child projection at path {ProjectionPath} for future {FutureId}")]
    internal static partial void FoundChildProjection(this ILogger<ResolveFutures> logger, string projectionPath, ProjectionFutureId futureId);
}
