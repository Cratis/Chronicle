// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Holds log messages for <see cref="RecordSubjectsOnUniqueConstraintClaims"/>.
/// </summary>
internal static partial class RecordSubjectsOnUniqueConstraintClaimsLogMessages
{
    [LoggerMessage(LogLevel.Debug, "Starting RecordSubjectsOnUniqueConstraintClaims patch - rebuilding unique constraint indexes to record the subject of each claim")]
    internal static partial void StartingPatch(this ILogger<RecordSubjectsOnUniqueConstraintClaims> logger);

    [LoggerMessage(LogLevel.Debug, "Found {Count} unique constraint(s) covering personal data for event store {EventStore}")]
    internal static partial void FoundUniqueConstraints(this ILogger<RecordSubjectsOnUniqueConstraintClaims> logger, EventStoreName eventStore, int count);

    [LoggerMessage(LogLevel.Debug, "Rebuilding constraint indexes for event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId}")]
    internal static partial void RebuildingConstraintIndexes(this ILogger<RecordSubjectsOnUniqueConstraintClaims> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Error, "Constraint index rebuild was not admitted for event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId}: {Error}; the patch stays pending")]
    internal static partial void FailedRebuildingConstraintIndexes(this ILogger<RecordSubjectsOnUniqueConstraintClaims> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, string error);

    [LoggerMessage(LogLevel.Debug, "Completed RecordSubjectsOnUniqueConstraintClaims patch")]
    internal static partial void PatchCompleted(this ILogger<RecordSubjectsOnUniqueConstraintClaims> logger);
}
