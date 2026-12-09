// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reactors;

internal static partial class ReactorsLogMessages
{
    [LoggerMessage(LogLevel.Information, "Registering Reactor '{Id}'")]
    internal static partial void RegisteringReactor(this ILogger<Reactors> logger, ReactorId id);

    [LoggerMessage(LogLevel.Information, "Subscribed to observation stream for Reactor '{Id}'")]
    internal static partial void ReactorObservationSubscribed(this ILogger<Reactors> logger, ReactorId id);

    [LoggerMessage(LogLevel.Information, "Reactor '{Id}' disconnected after connection loss")]
    internal static partial void ReactorDisconnected(this ILogger<Reactors> logger, ReactorId id);

    [LoggerMessage(LogLevel.Trace, "Discover all Reactors")]
    internal static partial void DiscoverAllReactors(this ILogger<Reactors> logger);

    [LoggerMessage(LogLevel.Trace, "Event of type {EventTypeId} was received for Reactor {ReactorId}")]
    internal static partial void EventReceived(this ILogger<Reactors> logger, EventTypeId eventTypeId, ReactorId reactorId);

    [LoggerMessage(LogLevel.Warning, "An error occurred while handling event of type {EventTypeId} was for Reactor {ReactorId}")]
    internal static partial void ErrorWhileHandlingEvent(this ILogger<Reactors> logger, Exception ex, EventTypeId eventTypeId, ReactorId reactorId);

    [LoggerMessage(LogLevel.Debug, "Handling event of type {EventTypeId} for Reactor {ReactorId} stopped because the reactor is shutting down")]
    internal static partial void HandlingEventInterruptedByShutdown(this ILogger<Reactors> logger, Exception ex, EventTypeId eventTypeId, ReactorId reactorId);

    [LoggerMessage(LogLevel.Warning, "Reactor {ReactorId} side-effect append failed while handling event of type {EventTypeId}, targeting event source id(s) {TargetEventSourceIds}: {Details}")]
    internal static partial void ReactorSideEffectAppendFailed(this ILogger<Reactors> logger, EventTypeId eventTypeId, ReactorId reactorId, string targetEventSourceIds, string details);

    [LoggerMessage(LogLevel.Trace, "Handling of events received for Reactor {ReactorId} completed")]
    internal static partial void EventHandlingCompleted(this ILogger<Reactors> logger, ReactorId reactorId);

    [LoggerMessage(LogLevel.Debug, "Reactor observation stream for '{Id}' was cancelled")]
    internal static partial void RegisteringReactorStreamCancelled(this ILogger<Reactors> logger, ReactorId id, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed to register Reactor '{Id}' — the reactive observation stream errored out")]
    internal static partial void RegisteringReactorFailed(this ILogger<Reactors> logger, ReactorId id, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Reactor observation stream for '{Id}' lost its connection to the kernel (stopping or unreachable) — reconnecting")]
    internal static partial void ReactorStreamLostConnection(this ILogger<Reactors> logger, ReactorId id, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Reconnecting Reactor '{Id}' after stream failure")]
    internal static partial void ReconnectingReactor(this ILogger<Reactors> logger, ReactorId id);

    [LoggerMessage(LogLevel.Information, "Reconnected {Count} reactor observation streams after stream failures")]
    internal static partial void ReactorsReconnected(this ILogger<Reactors> logger, int count);

    [LoggerMessage(LogLevel.Debug, "Skipping reconnect of Reactor {Id} because its handler is no longer current or was cancelled")]
    internal static partial void SkippingStaleReactorReconnect(this ILogger<Reactors> logger, ReactorId id);

    [LoggerMessage(LogLevel.Warning, "Reactor observation stream for '{Id}' completed without error — re-subscribing so the reactor keeps observing (a cross-store/inbox observer whose stream the kernel closes rather than tails would otherwise silently stop)")]
    internal static partial void RegisteringReactorStreamCompleted(this ILogger<Reactors> logger, ReactorId id);

    [LoggerMessage(LogLevel.Error, "Reactor '{Id}' could not re-register after its observation stream ended")]
    internal static partial void ReactorReconnectFailed(this ILogger<Reactors> logger, ReactorId id, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed to activate Reactor '{ReactorId}' for replay notification '{ReplayState}'")]
    internal static partial void FailedActivatingReactorForReplayNotification(this ILogger<Reactors> logger, Exception ex, ReactorId reactorId, ReplayState replayState);

    [LoggerMessage(LogLevel.Error, "Failed to enter the delivery scope for Reactor {ReactorId} and replay notification {ReplayState}")]
    internal static partial void FailedEnteringDeliveryScopeForReactorReplayNotification(this ILogger<Reactors> logger, Exception ex, ReactorId reactorId, ReplayState replayState);

    [LoggerMessage(LogLevel.Error, "Reactor {ObserverId} was refused store entitlement for event store {EventStore}. Observation will retry with backoff.")]
    internal static partial void ReactorStoreAccessRefused(this ILogger<Reactors> logger, string observerId, string eventStore);

    [LoggerMessage(LogLevel.Warning, "Reactor {ObserverId} rejected delivery for partition {Partition}: {Rejection}")]
    internal static partial void ReactorDeliveryRejected(this ILogger<Reactors> logger, ReactorId observerId, string partition, DeliveryRejection rejection);
}
