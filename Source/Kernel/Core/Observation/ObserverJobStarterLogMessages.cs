// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Log messages for <see cref="ObserverJobStarter{TJob, TRequest}"/>.
/// </summary>
internal static partial class ObserverJobStarterLogMessages
{
    [LoggerMessage(LogLevel.Debug, "Found already running job {JobId}. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void FoundRunningJob(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Debug, "Found stopped job {JobId}. Resuming it. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void FoundStoppedJob(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Debug, "Need to start new job. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void NeedToStartJob(
        this ILogger logger,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Could not start job: {Error}. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void CouldNotStartJob(
        this ILogger logger,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        StartJobError error);

    [LoggerMessage(LogLevel.Warning, "Could not resume stopped job {JobId} - nothing will drive it forward. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void CouldNotResumeJob(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Deleting job {JobId} that stayed in preparation without a step - nothing will ever drive it forward. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void DeletingAbandonedPreparingJob(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Dropping stopped job {JobId} that was never prepared and can never resume. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void DroppingJobThatCanNeverResume(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Could not drop stopped job {JobId} that can never resume. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void CouldNotDropJob(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        Exception exception);

    [LoggerMessage(LogLevel.Warning, "Stopped job {JobId} never prepared a step and can not be resumed - removing it so catch-up can start a new job. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void RemovingUnresumableJob(
        this ILogger logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);
}
