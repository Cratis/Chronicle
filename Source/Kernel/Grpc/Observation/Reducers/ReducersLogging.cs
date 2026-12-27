// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Observation.Reducers;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ReducersLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Ignoring unknown or completed reducer delivery {DeliveryId} for partition {Partition}")]
    internal static partial void UnknownDeliveryResult(this ILogger<Reducers> logger, ulong deliveryId, string partition);

    [LoggerMessage(LogLevel.Warning, "The result of reducer delivery {DeliveryId} for partition {Partition} could not be read, failing the delivery so it is retried")]
    internal static partial void UnreadableDeliveryResult(this ILogger<Reducers> logger, ulong deliveryId, string partition, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Reducer observe method invoked")]
    internal static partial void Observe(this ILogger<Reducers> logger);

    [LoggerMessage(LogLevel.Debug, "Registering Reducer {ReducerId} from connection {ConnectionId} with event store {EventStore} and namespace {@Namespace} for event sequence {EventSequenceId}")]
    internal static partial void Registering(this ILogger<Reducers> logger, ReducerId reducerId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Debug, "Subscribing reducer {ReducerId} from connection {ConnectionId} with event store {EventStore} and namespace {@Namespace} for event sequence {EventSequenceId}")]
    internal static partial void Subscribing(this ILogger<Reducers> logger, ReducerId reducerId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Debug, "Reducer {ReducerId} disconnected from connection {ConnectionId} with event store {EventStore} and namespace {@Namespace} for event sequence {EventSequenceId}")]
    internal static partial void Disconnected(this ILogger<Reducers> logger, ReducerId reducerId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Debug, "Reducer {ReducerId} observer stream disconnected from connection {ConnectionId}")]
    internal static partial void ObserverStreamDisconnected(this ILogger<Reducers> logger, ObserverId reducerId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "Reducer {ReducerId} disconnected ungracefully from connection {ConnectionId}")]
    internal static partial void DisconnectedUngracefully(this ILogger<Reducers> logger, ObserverId reducerId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Information, "Reducer {ReducerId} stream from connection {ConnectionId} ended after a later stream replaced it - keeping the subscription")]
    internal static partial void StreamReplacedKeepingSubscription(this ILogger<Reducers> logger, ObserverId reducerId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "Failed to release reducer {ReducerId} registration from connection {ConnectionId}")]
    internal static partial void FailedToReleaseRegistration(this ILogger<Reducers> logger, ObserverId reducerId, ConnectionId connectionId, Exception exception);

    [LoggerMessage(LogLevel.Error, "Error occurred for reducer {ReducerId} from connection {ConnectionId} - disengaging")]
    internal static partial void Disengage(this ILogger<Reducers> logger, ObserverId reducerId, ConnectionId connectionId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "A reducer registration could not verify connection {ConnectionId} across the cluster")]
    internal static partial void ConnectionOwnershipUnverifiable(this ILogger<Reducers> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "A reducer registration for connection {ConnectionId} was refused because the connection is not available to the caller (event store {EventStore}, namespace {Namespace})")]
    internal static partial void ConnectionNotAvailableToCaller(this ILogger<Reducers> logger, ConnectionId connectionId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Reducer {ReducerId} sends {Size} characters of state for partition {Partition} with every reduce - a read model this large makes each batch cost memory proportional to its size; consider splitting it into smaller read models")]
    internal static partial void LargeInitialState(this ILogger<Reducers> logger, ObserverId reducerId, string partition, int size);

    [LoggerMessage(LogLevel.Information, "Subscribing reducer {ReducerId} from connection {ConnectionId} timed out on attempt {Attempt} while its observer was busy; asking again on the same stream")]
    internal static partial void SubscribingTimedOut(this ILogger<Reducers> logger, ReducerId reducerId, ConnectionId connectionId, int attempt);
}
