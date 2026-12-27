// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Observation.Reactors;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ReactorsLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Ignoring unknown or completed reactor delivery {DeliveryId} for partition {Partition}")]
    internal static partial void UnknownDeliveryResult(this ILogger<Reactors> logger, ulong deliveryId, string partition);

    [LoggerMessage(LogLevel.Debug, "Reactor observe method invoked")]
    internal static partial void Observe(this ILogger<Reactors> logger);

    [LoggerMessage(LogLevel.Debug, "Registering Reactor {ReactorId} from connection {ConnectionId} with event store {EventStore} and namespace {@Namespace} for event sequence {EventSequenceId}")]
    internal static partial void Registering(this ILogger<Reactors> logger, ReactorId reactorId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Debug, "Subscribing reactor {ReactorId} from connection {ConnectionId} with event store {EventStore} and namespace {@Namespace} for event sequence {EventSequenceId}")]
    internal static partial void Subscribing(this ILogger<Reactors> logger, ReactorId reactorId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Debug, "Reactor {ReactorId} disconnected from connection {ConnectionId} with event store {EventStore} and namespace {@Namespace} for event sequence {EventSequenceId}")]
    internal static partial void Disconnected(this ILogger<Reactors> logger, ReactorId reactorId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Information, "Reactor {ReactorId} observer stream disconnected from connection {ConnectionId}")]
    internal static partial void ObserverStreamDisconnected(this ILogger<Reactors> logger, ObserverId reactorId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "Reactor {ReactorId} disconnected ungracefully from connection {ConnectionId}")]
    internal static partial void DisconnectedUngracefully(this ILogger<Reactors> logger, ObserverId reactorId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Information, "Reactor {ReactorId} stream from connection {ConnectionId} ended after a later stream replaced it - keeping the subscription")]
    internal static partial void StreamReplacedKeepingSubscription(this ILogger<Reactors> logger, ObserverId reactorId, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "Failed to release reactor {ReactorId} registration from connection {ConnectionId}")]
    internal static partial void FailedToReleaseRegistration(this ILogger<Reactors> logger, ObserverId reactorId, ConnectionId connectionId, Exception exception);

    [LoggerMessage(LogLevel.Error, "Error occurred for reactor {ReactorId} from connection {ConnectionId} - disengaging")]
    internal static partial void Disengage(this ILogger<Reactors> logger, ObserverId reactorId, ConnectionId connectionId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "A reactor registration could not verify connection {ConnectionId} across the cluster")]
    internal static partial void ConnectionOwnershipUnverifiable(this ILogger<Reactors> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "A reactor registration for connection {ConnectionId} was refused because the connection is not available to the caller (event store {EventStore}, namespace {Namespace})")]
    internal static partial void ConnectionNotAvailableToCaller(this ILogger<Reactors> logger, ConnectionId connectionId, Concepts.EventStoreName eventStore, Concepts.EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Subscribing reactor {ReactorId} from connection {ConnectionId} timed out on attempt {Attempt} while its observer was busy; asking again on the same stream")]
    internal static partial void SubscribingTimedOut(this ILogger<Reactors> logger, ReactorId reactorId, ConnectionId connectionId, int attempt);
}
