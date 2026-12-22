// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Holds log messages for <see cref="RebuildConstraintIndexesForUtcInstants"/>.
/// </summary>
internal static partial class RebuildConstraintIndexesForUtcInstantsLogMessages
{
    [LoggerMessage(LogLevel.Debug, "Starting RebuildConstraintIndexesForUtcInstants patch - rebuilding unique constraint indexes for UTC instant keys")]
    internal static partial void StartingPatch(this ILogger<RebuildConstraintIndexesForUtcInstants> logger);

    [LoggerMessage(LogLevel.Debug, "Found {Count} unique constraint(s) with possible date-time values for event store {EventStore}")]
    internal static partial void FoundUniqueConstraints(this ILogger<RebuildConstraintIndexesForUtcInstants> logger, EventStoreName eventStore, int count);

    [LoggerMessage(LogLevel.Warning, "Could not read the schema for event type {EventTypeId}; including its unique constraints in the rebuild")]
    internal static partial void CouldNotReadSchema(this ILogger<RebuildConstraintIndexesForUtcInstants> logger, EventTypeId eventTypeId, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Rebuilding constraint indexes for event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId}")]
    internal static partial void RebuildingConstraintIndexes(this ILogger<RebuildConstraintIndexesForUtcInstants> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Error, "Constraint index rebuild was not admitted for event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId}: {Error}; the patch stays pending")]
    internal static partial void FailedRebuildingConstraintIndexes(this ILogger<RebuildConstraintIndexesForUtcInstants> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, string error);

    [LoggerMessage(LogLevel.Debug, "Completed RebuildConstraintIndexesForUtcInstants patch")]
    internal static partial void PatchCompleted(this ILogger<RebuildConstraintIndexesForUtcInstants> logger);
}
