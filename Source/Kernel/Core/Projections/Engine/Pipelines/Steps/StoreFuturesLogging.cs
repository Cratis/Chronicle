// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

internal static partial class StoreFuturesLogging
{
    [LoggerMessage(LogLevel.Debug, "Stored future {FutureId} for projection {ProjectionId}")]
    internal static partial void StoredFuture(this ILogger<StoreFutures> logger, ProjectionFutureId futureId, ProjectionId projectionId);

    [LoggerMessage(LogLevel.Warning, "Could not enforce the pending cap for projection {ProjectionId} ({FailureType}). The next deferred event tries again")]
    internal static partial void FailedEnforcingPendingCap(this ILogger<StoreFutures> logger, ProjectionId projectionId, string failureType);
}
