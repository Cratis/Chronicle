// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reducers;

internal static partial class ReducersLogMessages
{
    [LoggerMessage(LogLevel.Debug, "Registering reducers")]
    internal static partial void RegisterReducers(this ILogger<Reducers> logger);

    [LoggerMessage(LogLevel.Trace, "Registering reducer with id '{ReducerId}', for event sequence '{EventSequenceId}'")]
    internal static partial void RegisterReducer(this ILogger<Reducers> logger, ReducerId reducerId, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Reducer '{ReducerType}' has no dispatchable methods and will not be registered with the kernel. Skipped public methods: {SkippedMethods}")]
    internal static partial void ReducerHasNoDispatchableMethods(this ILogger<Reducers> logger, Type reducerType, string skippedMethods);

    [LoggerMessage(LogLevel.Warning, "Type '{ReducerType}' declares a near-miss static Reduce method but no supported self-reduction signature; it will not be registered")]
    internal static partial void SelfReducerNearMiss(this ILogger<Reducers> logger, Type reducerType);

    [LoggerMessage(LogLevel.Warning, "Could not fingerprint reducer '{ReducerType}'; using a conservative fingerprint that replays when the reducer's assembly changes")]
    internal static partial void ReducerFingerprintFailed(this ILogger<Reducers> logger, Type reducerType, Exception exception);

    [LoggerMessage(LogLevel.Warning, "An error occurred while handling events with sequence number {StartSequenceNumber} to {EndSequenceNumber} was for Reducer {ReducerId}")]
    internal static partial void ErrorWhileHandlingEvents(this ILogger<Reducers> logger, Exception ex, EventSequenceNumber startSequenceNumber, EventSequenceNumber endSequenceNumber, ReducerId reducerId);

    [LoggerMessage(LogLevel.Debug, "Reducing events with sequence number {StartSequenceNumber} to {EndSequenceNumber} for Reducer {ReducerId} stopped because the reducer is shutting down")]
    internal static partial void ReducingInterruptedByShutdown(this ILogger<Reducers> logger, Exception ex, EventSequenceNumber startSequenceNumber, EventSequenceNumber endSequenceNumber, ReducerId reducerId);

    [LoggerMessage(LogLevel.Error, "Reducer {ReducerId} failed reducing events with sequence number {StartSequenceNumber} to {EndSequenceNumber}: {ErrorMessages}")]
    internal static partial void ReducerFailed(this ILogger<Reducers> logger, ReducerId reducerId, EventSequenceNumber startSequenceNumber, EventSequenceNumber endSequenceNumber, string errorMessages);

    [LoggerMessage(LogLevel.Error, "Notifying observers of the read model changed by Reducer {ReducerId} failed after the reply was sent")]
    internal static partial void ReducerObserverNotificationFailed(this ILogger<Reducers> logger, ReducerId reducerId, Exception ex);

    [LoggerMessage(LogLevel.Trace, "Handling of events received for Reducer {ReducerId} completed")]
    internal static partial void EventHandlingCompleted(this ILogger<Reducers> logger, ReducerId reducerId);

    [LoggerMessage(LogLevel.Debug, "Reconnecting Reducer '{ReducerId}' after stream failure")]
    internal static partial void ReconnectingReducer(this ILogger<Reducers> logger, ReducerId reducerId);

    [LoggerMessage(LogLevel.Information, "Reconnected {Count} reducer observation streams after stream failures")]
    internal static partial void ReducersReconnected(this ILogger<Reducers> logger, int count);

    [LoggerMessage(LogLevel.Debug, "Reducer observation stream for '{ReducerId}' was cancelled")]
    internal static partial void ReducerStreamCancelled(this ILogger<Reducers> logger, ReducerId reducerId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Reducer observation stream for '{ReducerId}' lost its connection to the kernel (stopping or unreachable) — reconnecting")]
    internal static partial void ReducerStreamLostConnection(this ILogger<Reducers> logger, ReducerId reducerId, Exception exception);

    [LoggerMessage(LogLevel.Error, "Reducer observation stream for '{ReducerId}' failed — reconnecting")]
    internal static partial void ReducerStreamFailed(this ILogger<Reducers> logger, ReducerId reducerId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Reducer observation stream for '{ReducerId}' completed without error — re-subscribing so the reducer keeps observing")]
    internal static partial void ReducerStreamCompleted(this ILogger<Reducers> logger, ReducerId reducerId);

    [LoggerMessage(LogLevel.Error, "Reducer '{ReducerId}' could not re-register after its observation stream ended")]
    internal static partial void ReducerReconnectFailed(this ILogger<Reducers> logger, ReducerId reducerId, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed to activate Reducer '{ReducerId}' for replay notification '{ReplayState}'")]
    internal static partial void FailedActivatingReducerForReplayNotification(this ILogger<Reducers> logger, Exception ex, ReducerId reducerId, ReplayState replayState);

    [LoggerMessage(LogLevel.Error, "Failed to enter the delivery scope for Reducer {ReducerId} and replay notification {ReplayState}")]
    internal static partial void FailedEnteringDeliveryScopeForReducerReplayNotification(this ILogger<Reducers> logger, Exception ex, ReducerId reducerId, ReplayState replayState);

    [LoggerMessage(LogLevel.Error, "Reducer {ObserverId} was refused store entitlement for event store {EventStore}. Observation will retry with backoff.")]
    internal static partial void ReducerStoreAccessRefused(this ILogger<Reducers> logger, string observerId, string eventStore);

    [LoggerMessage(LogLevel.Warning, "Reducer {ObserverId} rejected delivery for partition {Partition}: {Rejection}")]
    internal static partial void ReducerDeliveryRejected(this ILogger<Reducers> logger, ReducerId observerId, string partition, DeliveryRejection rejection);
}
