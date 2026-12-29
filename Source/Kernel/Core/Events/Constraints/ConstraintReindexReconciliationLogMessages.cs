// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

internal static partial class ConstraintReindexReconciliationLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Failed looking for owed constraint index rebuilds in event store {EventStore}; it is tried again")]
    internal static partial void SweepFailedForEventStore(this ILogger<ConstraintReindexReconciliation> logger, EventStoreName eventStore, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Failed looking for owed constraint index rebuilds; it is tried again")]
    internal static partial void SweepFailed(this ILogger<ConstraintReindexReconciliation> logger, Exception exception);
}
