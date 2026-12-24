// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ProjectionFuturesLogging
{
    [LoggerMessage(LogLevel.Warning, "Failed to remove future {FutureId} at sequence number {SequenceNumber} for projection {ProjectionId}; it is from an event sequence the projection no longer reads ({FailureType})")]
    internal static partial void FailedToRemoveFutureFromPreviousSequence(this ILogger<ProjectionFutures> logger, string failureType, ProjectionFutureId futureId, EventSequenceNumber sequenceNumber, ProjectionId projectionId);
}
