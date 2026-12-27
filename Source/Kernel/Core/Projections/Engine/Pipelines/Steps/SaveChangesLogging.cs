// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class SaveChangesLogging
{
    [LoggerMessage(LogLevel.Warning, "Could not check whether projection {Projection} is watched; discovering parents affected by the removal")]
    internal static partial void AskingWhetherWatchedFailed(this ILogger<SaveChanges> logger, Exception exception, ProjectionId projection);

    [LoggerMessage(LogLevel.Error, "Projection {Projection} {WriteShape}, which needs a sink that writes exactly once, but sink type {SinkType} cannot guarantee that. An event that is delivered again, or a failed partition that is retried, can be applied twice and a counter will drift. Use a sink that guarantees it, or {Alternative} in this projection")]
    internal static partial void SinkCannotWriteExactlyOnce(this ILogger<SaveChanges> logger, ProjectionId projection, string writeShape, string sinkType, string alternative);

    [LoggerMessage(LogLevel.Warning, "Projection {Projection} saved the read model for event with sequence number {SequenceNumber}, but storing its changeset failed with {ExceptionType}; the changeset is missing from the stored changesets")]
    internal static partial void StoringChangesetFailed(this ILogger<SaveChanges> logger, ProjectionId projection, ulong sequenceNumber, string exceptionType);

    [LoggerMessage(LogLevel.Trace, "Saving result for event with sequence number {SequenceNumber}")]
    internal static partial void SavingResult(this ILogger<SaveChanges> logger, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Trace, "No changes to save for event with sequence number {SequenceNumber}")]
    internal static partial void NotSaving(this ILogger<SaveChanges> logger, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Not saving for event with sequence number {SequenceNumber} - event was deferred")]
    internal static partial void NotSavingDueToDeferred(this ILogger<SaveChanges> logger, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Not saving for event with sequence number {SequenceNumber} - write was superseded by the stored watermark")]
    internal static partial void NotSavingSupersededWrite(this ILogger<SaveChanges> logger, ulong sequenceNumber);
}
