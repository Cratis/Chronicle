// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name

internal static partial class BranchCatalogLogMessages
{
    [LoggerMessage(LogLevel.Information, "Registered rehearsal '{Rehearsal}' (merge allowed: {AllowMerge})")]
    internal static partial void RehearsalRegistered(this ILogger<BranchCatalog> logger, RehearsalName rehearsal, bool allowMerge);

    [LoggerMessage(LogLevel.Information, "Started branch '{Name}' with id '{Id}' from '{Origin}' at {ForkPoint}")]
    internal static partial void BranchStarted(this ILogger<BranchCatalog> logger, BranchName name, BranchId id, BranchOrigin origin, EventSequenceNumber forkPoint);

    [LoggerMessage(LogLevel.Information, "Renewed branch '{Name}' with id '{Id}' until {LeaseExpires}")]
    internal static partial void BranchRenewed(this ILogger<BranchCatalog> logger, BranchName name, BranchId id, DateTimeOffset? leaseExpires);

    [LoggerMessage(LogLevel.Information, "Discarded branch '{Name}' with id '{Id}'")]
    internal static partial void BranchDiscarded(this ILogger<BranchCatalog> logger, BranchName name, BranchId id);

    [LoggerMessage(LogLevel.Information, "Merged '{Name}' with id '{Id}': {MergedEvents} events")]
    internal static partial void BranchMerged(this ILogger<BranchCatalog> logger, BranchName name, BranchId id, int mergedEvents);

    [LoggerMessage(LogLevel.Debug, "Retrying storage removal for '{Name}' with id '{Id}'")]
    internal static partial void RetryingStorageRemoval(this ILogger<BranchCatalog> logger, BranchName name, BranchId id);

    [LoggerMessage(LogLevel.Information, "Branch '{Name}' with id '{Id}' is now {Status}")]
    internal static partial void BranchStatusChanged(this ILogger<BranchCatalog> logger, BranchName name, BranchId id, BranchStatus status);
}
