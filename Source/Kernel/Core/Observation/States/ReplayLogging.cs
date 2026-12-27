// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.States;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ReplayLogMessages
{
    [LoggerMessage(LogLevel.Trace, "Entering replay state")]
    internal static partial void Entering(this ILogger<Replay> logger);

    [LoggerMessage(LogLevel.Trace, "Existing replay job running, will let it finish")]
    internal static partial void FinishingExistingReplayJob(this ILogger<Replay> logger);

    [LoggerMessage(LogLevel.Trace, "Existing replay job found - resuming")]
    internal static partial void ResumingReplayJob(this ILogger<Replay> logger);

    [LoggerMessage(LogLevel.Trace, "Start new replay job")]
    internal static partial void StartReplayJob(this ILogger<Replay> logger);

    [LoggerMessage(LogLevel.Warning, "The handled event counts per partition could not be removed when the replay began. The replay continues, but the counts may include events handled before it")]
    internal static partial void FailedRemovingHandledCounts(this ILogger<Replay> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Replay {JobId} is started again from the first event because the event types changed while it was paused")]
    internal static partial void StartingPausedReplayAgain(this ILogger<Replay> logger, JobId jobId);

    [LoggerMessage(LogLevel.Warning, "The event types changed while the replay was paused, but it was started again recently. The replay waits before it is started again")]
    internal static partial void HoldingBackPausedReplayReplacement(this ILogger<Replay> logger);

    [LoggerMessage(LogLevel.Warning, "The event types changed while the replay was paused, but a new replay may not be started yet. The paused replay is kept")]
    internal static partial void KeepingOutdatedPausedReplay(this ILogger<Replay> logger, Exception exception);
}

internal static class ReplayScopes
{
    internal static IDisposable? BeginReplayScope(this ILogger<Replay> logger, ObserverId observerId, ObserverKey observerKey) =>
        logger.BeginScope(new
        {
            ObserverId = observerId,
            observerKey.EventStore,
            observerKey.Namespace,
            observerKey.EventSequenceId
        });
}
