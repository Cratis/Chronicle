// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

internal static partial class ConstraintReindexAdmissionLogMessages
{
    [LoggerMessage(LogLevel.Error, "Failed starting a deferred constraint reindex of event sequence {EventSequenceId}")]
    internal static partial void FailedStartingDeferredReindex(this ILogger logger, EventSequenceId eventSequenceId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "A deferred constraint reindex of event sequence {EventSequenceId} was not admitted: {Error}")]
    internal static partial void DeferredReindexNotAdmitted(this ILogger logger, EventSequenceId eventSequenceId, string error);

    [LoggerMessage(LogLevel.Error, "The outstanding constraint reindex jobs of event sequence {EventSequenceId} could not be read, so the requested reindex waits")]
    internal static partial void FailedReadingOutstandingReindexes(this ILogger logger, EventSequenceId eventSequenceId, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed reporting that constraint reindex job {JobId} ended")]
    internal static partial void FailedReportingReindexEnded(this ILogger logger, Guid jobId, Exception exception);
}
