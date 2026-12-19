// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Log messages of the scheduled appends.
/// </summary>
internal static partial class ScheduledAppendsLogging
{
    [LoggerMessage(LogLevel.Warning, "Delivering the scheduled append '{Key}' revision {Revision} to '{EventSequenceId}' was refused with an exception")]
    internal static partial void DeliveryFailed(this ILogger<ScheduledAppendsDelivery> logger, Exception exception, string eventSequenceId, string key, long revision);

    [LoggerMessage(LogLevel.Debug, "Postponed the scheduled append '{Key}' revision {Revision} to '{EventSequenceId}' until {NextAttempt} because the event source is being merged")]
    internal static partial void DeliveryPostponedForMerge(this ILogger<ScheduledAppendsDelivery> logger, string eventSequenceId, string key, long revision, DateTimeOffset nextAttempt);

    [LoggerMessage(LogLevel.Error, "Giving up delivering the scheduled append '{Key}' revision {Revision} to '{EventSequenceId}': {Error}")]
    internal static partial void DeliveryGaveUp(this ILogger<ScheduledAppendsDelivery> logger, string eventSequenceId, string key, long revision, string error);
}
