// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

internal static partial class ObserverDormancyLogging
{
    [LoggerMessage(LogLevel.Debug, "Releasing the observer: it has been subscribed with nothing to do for {DormantPeriod}")]
    internal static partial void ReleasingDormantObserver(this ILogger<Observer> logger, TimeSpan dormantPeriod);

    [LoggerMessage(LogLevel.Warning, "The appended events queue could not keep the subscription of the observer that is being released; it leaves the ordinary way")]
    internal static partial void KeepingDormantEntryFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "The appended events queue did not keep the subscription of the observer that is being released; its stored state is left as it is and the queue wakes it from its cursor")]
    internal static partial void DormantReleaseWasNotKept(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Resuming the observer from its durable subscription failed; it catches up from its cursor")]
    internal static partial void ResumeFromDormancyFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "The appended events queue could not drop the stored subscription that could not be restored")]
    internal static partial void ForgettingDormantEntryFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Routing the observer after it woke failed; the watchdog routes it again")]
    internal static partial void RoutingAfterWakeFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Repairing the deliveries held back before the observer was released failed")]
    internal static partial void RepairingHeldBackAfterWakeFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Handing the observer to another client after it woke failed; the watchdog tries again")]
    internal static partial void PromotingAfterWakeFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Debug, "The supervisor of the observer could not be told or asked which connection serves it; the observer relies on its own record")]
    internal static partial void SharingBindingFailed(this ILogger<Observer> logger, Exception exception);
}
