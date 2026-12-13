// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions;

/// <summary>
/// Log messages for <see cref="EventStoreSubscriptions"/>.
/// </summary>
internal static partial class EventStoreSubscriptionsLogging
{
    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' targeting event store '{EventStore}' was not ready within {TimeoutSeconds} seconds; it may still activate asynchronously")]
    internal static partial void SubscriptionNotReady(this ILogger logger, string eventStore, string subscriptionId, int timeoutSeconds);
}
