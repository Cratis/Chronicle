// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

internal static partial class ConstraintReindexReconcilerLogMessages
{
    [LoggerMessage(LogLevel.Information, "Every constraint index rebuild owed for constraints {Constraints} in event store {EventStore} has been started, or is no longer needed")]
    internal static partial void SettledObligation(this ILogger<ConstraintReindexReconciler> logger, EventStoreName eventStore, string constraints);

    [LoggerMessage(LogLevel.Warning, "A constraint index rebuild is still owed for event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId}, constraint {Constraint}, since {Age}. Until it starts, the constraint can accept a duplicate of a value in an earlier event. It is tried again every few minutes, and the ReindexConstraints operation can start it. Reason: {Reason}")]
    internal static partial void RebuildIsStillOwed(this ILogger<ConstraintReindexReconciler> logger, EventStoreName eventStore, string @namespace, string eventSequenceId, string constraint, TimeSpan age, string reason);

    [LoggerMessage(LogLevel.Error, "Failed starting the constraint index rebuilds owed for constraints {Constraints} in event store {EventStore}; they are tried again")]
    internal static partial void FailedSettlingObligation(this ILogger<ConstraintReindexReconciler> logger, EventStoreName eventStore, string constraints, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Failed recording the constraint reindex started for event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId}; it may be started once more")]
    internal static partial void FailedCoveringObligations(this ILogger<ConstraintReindexReconciler> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, Exception exception);
}
