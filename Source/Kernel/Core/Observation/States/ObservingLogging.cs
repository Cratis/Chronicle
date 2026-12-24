// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.States;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ObservingLogMessages
{
    [LoggerMessage(LogLevel.Trace, "Entering observing state")]
    internal static partial void Entering(this ILogger<Observing> logger);

    [LoggerMessage(LogLevel.Trace, "Subscribing to stream from event sequence number {EventSequenceNumber}")]
    internal static partial void SubscribingToStream(this ILogger<Observing> logger, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Events were missed after subscribing to queue - next expected: {NextEventSequenceNumber}, current tail: {TailEventSequenceNumber}. Transitioning back to Routing to catch up.")]
    internal static partial void EventsMissedAfterSubscription(this ILogger<Observing> logger, EventSequenceNumber nextEventSequenceNumber, EventSequenceNumber tailEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Could not determine whether healthy partitions missed events. Leaving it to the watchdog.")]
    internal static partial void CouldNotDetermineMissedEvents(this ILogger<Observing> logger, Exception exception);
}

internal static class ObservingScopes
{
    internal static IDisposable? BeginObservingScope(
        this ILogger<Observing> logger,
        ObserverState state,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId) =>
        logger.BeginScope(new
        {
            ObserverId = state.Identifier,
            EventStore = eventStore,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId
        });
}
