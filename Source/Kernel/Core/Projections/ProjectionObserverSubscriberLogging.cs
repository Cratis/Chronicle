// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Log messages for <see cref="ProjectionObserverSubscriber"/>.
/// </summary>
internal static partial class ProjectionObserverSubscriberLogging
{
    [LoggerMessage(LogLevel.Warning, "Projection pipeline for key {Key} is not yet ready — event will be retried as a failed partition")]
    internal static partial void PipelineNotReady(this ILogger<ProjectionObserverSubscriber> logger, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Error, "Failed building the projection pipeline for key {Key} — events will fail their partition with this cause until the projection definition is corrected")]
    internal static partial void FailedBuildingPipeline(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Warning, "An error occurred while handling to projection pipeline for key {Key}. Last successfully observed event was {LastObservedEventSequenceNumber}")]
    internal static partial void ErrorHandling(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key, ulong lastObservedEventSequenceNumber);

    [LoggerMessage(LogLevel.Error, "Failed to notify watchers of committed changes for projection {Key}")]
    internal static partial void NotificationFailed(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Error, "Could not confirm the writes made before a failure for projection {Key} — the events are delivered again from the first event of the run")]
    internal static partial void ConfirmingHandledWritesFailed(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Error, "Could not report a collected write failure at event {EventSequenceNumber} for projection {Key}")]
    internal static partial void ReportingCollectedFailureFailed(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Trace, "Successfully handled event {EventSequenceNumber} for projection pipeline for key {Key}")]
    internal static partial void SuccessfullyHandledEvent(this ILogger<ProjectionObserverSubscriber> logger, ulong eventSequenceNumber, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Warning, "Preparing a page of events for projection pipeline for key {Key} failed — the page is handled without preparation")]
    internal static partial void FailedPreparingPage(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Trace, "Skipping notification for projection {Key} because nobody watches")]
    internal static partial void SkippingNotificationNobodyWatches(this ILogger<ProjectionObserverSubscriber> logger, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Warning, "Could not check whether projection {Key} is watched; proceeding with notification")]
    internal static partial void AskingWhetherWatchedFailed(this ILogger<ProjectionObserverSubscriber> logger, Exception exception, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Trace, "Successfully handled all events for projection pipeline for key {Key}")]
    internal static partial void SuccessfullyHandledAllEvents(this ILogger<ProjectionObserverSubscriber> logger, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Information, "Skipping event {EventType} at {EventSequenceNumber} for key {Key} - the current projection definition does not take part in it")]
    internal static partial void SkippedEventNotInProjection(this ILogger<ProjectionObserverSubscriber> logger, EventType eventType, ulong eventSequenceNumber, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Information, "Refreshing stale projection pipeline for key {Key} - the engine holds a newer definition than the cached one")]
    internal static partial void RefreshingStalePipeline(this ILogger<ProjectionObserverSubscriber> logger, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Debug, "Silo is shutting down; skipping definition change unsubscribe for key {Key}")]
    internal static partial void SkippingDefinitionUnsubscribeDuringShutdown(this ILogger<ProjectionObserverSubscriber> logger, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Warning, "Notifying the parents affected by a join removal failed for key {Key}; watchers may miss those changes")]
    internal static partial void NotifyingAffectedParentsFailed(this ILogger<ProjectionObserverSubscriber> logger, Exception ex, ObserverSubscriberKey key);

    [LoggerMessage(LogLevel.Information, "Projection {Key} of a rehearsal waits for production's projection to handle the events up to {Watermark}; the events are delivered again shortly")]
    internal static partial void WaitingForProduction(this ILogger<ProjectionObserverSubscriber> logger, ObserverSubscriberKey key, EventSequenceNumber watermark);
}
