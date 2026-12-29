// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions;

/// <summary>
/// Log messages for <see cref="EventStoreSubscriptions"/>.
/// </summary>
internal static partial class EventStoreSubscriptionsLogging
{
    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' targeting event store '{EventStore}' was registered without event types from source event store '{SourceEventStore}'; it receives no events (or keeps the event types it was registered with before)")]
    internal static partial void SubscriptionWithoutEventTypes(this ILogger logger, string eventStore, string subscriptionId, string sourceEventStore);

    [LoggerMessage(LogLevel.Error, "The change to event store subscription '{SubscriptionId}' targeting event store '{EventStore}' could not be appended ({Codes}): {Errors}")]
    internal static partial void SubscriptionAppendRefused(this ILogger logger, string eventStore, string subscriptionId, string codes, string errors);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' targeting event store '{EventStore}' was not ready within {TimeoutSeconds} seconds; it may still activate asynchronously")]
    internal static partial void SubscriptionNotReady(this ILogger logger, string eventStore, string subscriptionId, int timeoutSeconds);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' targeting event store '{EventStore}' was superseded before becoming ready")]
    internal static partial void SubscriptionSuperseded(this ILogger logger, string eventStore, string subscriptionId);

    [LoggerMessage(LogLevel.Warning, "Could not reconcile event store subscription '{SubscriptionId}' targeting event store '{EventStore}'; reconciliation will retry")]
    internal static partial void SubscriptionReconcileFailed(this ILogger logger, Exception exception, string eventStore, string subscriptionId);

    [LoggerMessage(LogLevel.Information, "Withdrew event store subscription '{SubscriptionId}' targeting event store '{EventStore}'")]
    internal static partial void SubscriptionWithdrawn(this ILogger logger, string eventStore, string subscriptionId);

    [LoggerMessage(LogLevel.Debug, "Did not withdraw event store subscription '{SubscriptionId}' targeting event store '{EventStore}': {Outcome}")]
    internal static partial void SubscriptionWithdrawalRefused(this ILogger logger, string eventStore, string subscriptionId, EventStoreSubscriptionWithdrawalOutcome outcome);

    [LoggerMessage(LogLevel.Warning, "Could not read the current revision of event store subscription '{SubscriptionId}' targeting event store '{EventStore}' after withdrawal; returning the outcome without it")]
    internal static partial void CurrentRevisionUnavailable(this ILogger logger, Exception exception, string eventStore, string subscriptionId);
}
