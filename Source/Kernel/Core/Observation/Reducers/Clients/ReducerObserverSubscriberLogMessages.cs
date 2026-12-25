// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

internal static partial class ReducerObserverSubscriberLogMessages
{
    [LoggerMessage(LogLevel.Error, "Failed to notify watchers of committed changes for reducer {ReducerId} in event store {EventStore} for namespace {Namespace}")]
    internal static partial void NotificationFailed(this ILogger<ReducerObserverSubscriber> logger, Exception exception, ObserverId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Trace, "Reducer {ReducerId} in event store {EventStore} for namespace {Namespace} received event of type {EventTypeId} in sequence {EventSequenceId} with sequence number {EventSequenceNumber}")]
    internal static partial void EventReceived(this ILogger<ReducerObserverSubscriber> logger, ObserverId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventTypeId eventTypeId, EventSequenceId eventSequenceId, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Reducer {ReducerId} in event store {EventStore} for namespace {Namespace} reported {ReportedEventSequenceNumber} as the last event it handled for partition {Partition}, but it was sent events {FirstEventSequenceNumber} to {LastEventSequenceNumber}. None of them are counted as handled. {Suppressed} warnings like this were left out before this one")]
    internal static partial void ImpossibleObservationReported(this ILogger<ReducerObserverSubscriber> logger, ObserverId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, Key partition, EventSequenceNumber reportedEventSequenceNumber, EventSequenceNumber firstEventSequenceNumber, EventSequenceNumber lastEventSequenceNumber, int suppressed);

    [LoggerMessage(LogLevel.Warning, "Reducer {ReducerId} in event store {EventStore} for namespace {Namespace} holds {Partitions} partition(s), because the encryption key store could not answer for their protected state. Causes: {Causes}")]
    internal static partial void HeldByKeyStore(this ILogger<ReducerObserverSubscriber> logger, ObserverId reducerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, int partitions, string causes);
}
