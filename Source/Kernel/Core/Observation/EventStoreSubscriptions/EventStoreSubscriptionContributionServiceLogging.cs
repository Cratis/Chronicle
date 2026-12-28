// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Log messages for <see cref="EventStoreSubscriptionContributionService"/>.
/// </summary>
internal static partial class EventStoreSubscriptionContributionServiceLogging
{
    [LoggerMessage(LogLevel.Warning, "Reconciling event store subscription '{SubscriptionId}' in event store '{EventStore}' after a contribution change failed; reconciliation will catch up")]
    internal static partial void ReconcileFailed(this ILogger<EventStoreSubscriptionContributionService> logger, Exception exception, string eventStore, string subscriptionId);
}
