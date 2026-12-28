// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Observation.Jobs;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ObservationJobLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Not all events were handled after performing '{JobName}' job. The last handled event sequence number was {LastSequenceNumber}")]
    internal static partial void NotAllEventsWereHandled(this ILogger<IJob> logger, string jobName, EventSequenceNumber lastSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "No events were handled after performing '{JobName}' job")]
    internal static partial void NoEventsWereHandled(this ILogger<IJob> logger, string jobName);

    [LoggerMessage(LogLevel.Warning, "Catch-up for observer {Observer} left {Count} incomplete partitions, exceeding the storage limit; catch-up will restart")]
    internal static partial void CatchUpIncompletePartitionLimitExceeded(this ILogger<CatchUpObserver> logger, ObserverKey observer, int count);

    [LoggerMessage(LogLevel.Warning, "Replay for observer {Observer} left {Count} incomplete partitions, exceeding the limit; the whole replay will run again")]
    internal static partial void ReplayIncompletePartitionLimitExceeded(this ILogger<ReplayObserver> logger, ObserverKey observer, int count);

    [LoggerMessage(LogLevel.Warning, "Replay for observer {Observer} left {Count} incomplete partitions, and a server of an earlier release in the cluster can not continue them; the whole replay will run again")]
    internal static partial void ReplayCanNotBeContinuedBesideEarlierRelease(this ILogger<ReplayObserver> logger, ObserverKey observer, int count);

    [LoggerMessage(LogLevel.Information, "Replay progress: {CompletedSteps}/{TotalSteps} partitions completed ({PercentComplete:F1}%). Last handled sequence number: {LastSequenceNumber}")]
    internal static partial void ReplayProgress(this ILogger<ReplayObserver> logger, int completedSteps, int totalSteps, double percentComplete, EventSequenceNumber lastSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Replay job {JobId} for observer {ObserverId} in event store {EventStore}, namespace {Namespace} is held because earlier replay work may still be running. Before removing the job, stop or restart every silo that ran it")]
    internal static partial void ReplayResumeHeld(this ILogger<ReplayObserver> logger, JobId jobId, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Information, "Replay job {JobId} for observer {ObserverId} was replaced by a newer replay; it does not run")]
    internal static partial void ReplacedReplaySkipsStart(this ILogger<ReplayObserver> logger, JobId jobId, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not read the observer's claim to check whether this replay job was replaced")]
    internal static partial void CouldNotCheckForReplacement(this ILogger<ReplayObserver> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Not every partition of the replay of observer '{ObserverId}' was rebuilt. Abandoning the replay and keeping the read model as it was before it started")]
    internal static partial void AbandoningReplay(this ILogger<ReplayObserver> logger, ObserverId observerId);

    [LoggerMessage(LogLevel.Information, "The replay of observer '{ObserverId}' was removed. Cancelling it and keeping the read model as it was before it started")]
    internal static partial void CancellingReplay(this ILogger<ReplayObserver> logger, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not verify that replay job {JobId} still owns observer '{ObserverId}'. The replay is not cancelled")]
    internal static partial void CancelledReplayOwnershipNotVerified(this ILogger<ReplayObserver> logger, JobId jobId, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not end the cancelled replay of observer '{ObserverId}' on every silo (attempt {Attempt})")]
    internal static partial void CancelledReplayTeardownFailed(this ILogger<ReplayObserver> logger, Exception exception, ObserverId observerId, int attempt);

    [LoggerMessage(LogLevel.Error, "Could not end the cancelled replay of observer '{ObserverId}' on every silo. The observer is kept replaying and is not resumed, so no silo writes live events to the abandoned replay; its watchdog recovers it")]
    internal static partial void CancelledReplayKeptReplaying(this ILogger<ReplayObserver> logger, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "The cancelled replay of observer '{ObserverId}' is refused, so it is not ended. The observer is kept replaying and is not resumed; its watchdog recovers it")]
    internal static partial void CancelledReplayRefused(this ILogger<ReplayObserver> logger, Exception exception, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "The final flush of the replay failed on a silo. The replay was abandoned and the read model keeps the state it had before the replay started")]
    internal static partial void ReplayAbandonedAfterFailedFlush(this ILogger<ReplayObserver> logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Could not finalize observer replay; failed partitions will remain unresolved")]
    internal static partial void ReplayFinalizationFailed(this ILogger<ReplayObserver> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "An attempt to end the replay of observer '{ObserverId}' failed")]
    internal static partial void ReplayEndAttemptFailed(this ILogger<ReplayObserver> logger, Exception exception, ObserverId observerId);

    [LoggerMessage(LogLevel.Error, "The replayed read model for observer '{ObserverId}' could not be completed and was not put in place. The observer continues from its position before the replay")]
    internal static partial void ReplayNotPromoted(this ILogger<ReplayObserver> logger, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not end the replay of observer '{ObserverId}' on every silo. The observer is kept replaying and handles no events until a new replay ends; its watchdog starts one")]
    internal static partial void UnfinishedReplayKeptReplaying(this ILogger<ReplayObserver> logger, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "A read model rebuilt by a replay of observer '{ObserverId}' may be live, but Chronicle could not confirm it. The observer is kept replaying, because continuing could apply events twice, and handles no events until a new replay succeeds; its watchdog starts one")]
    internal static partial void UnconfirmedReplayKeptReplaying(this ILogger<ReplayObserver> logger, Exception exception, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not read the earlier replays of observer '{ObserverId}'. Any that was not confirmed is kept, and holds the observer in replay if a later replay does not succeed")]
    internal static partial void CouldNotReadUnconfirmedReplays(this ILogger<ReplayObserver> logger, Exception? exception, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not remove the unconfirmed replay '{ReplayJobId}' of observer '{ObserverId}'. It holds the observer in replay if a later replay does not succeed")]
    internal static partial void CouldNotRemoveUnconfirmedReplay(this ILogger<ReplayObserver> logger, Exception? exception, JobId replayJobId, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not recommend a new replay of observer '{ObserverId}'")]
    internal static partial void CouldNotRecommendReplay(this ILogger<ReplayObserver> logger, Exception exception, ObserverId observerId);

    [LoggerMessage(LogLevel.Error, "Could not notify observer that replay completed; replay or recovery must be retried")]
    internal static partial void ReplayCompletionNotificationFailed(this ILogger<ReplayObserver> logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "CatchUpObserver reader scope [{ScopeEventTypes}] is narrower than the request's event types; also enumerating keys for [{MissingEventTypes}]")]
    internal static partial void CatchUpScopeNarrowerThanRequest(this ILogger<IJob> logger, string scopeEventTypes, string missingEventTypes);

    [LoggerMessage(LogLevel.Information, "CatchUpObserver prepared no job steps: {KeysEnumerated} keys enumerated, {FailedKeysSkipped} skipped as failed, {EventTypeCount} reader-scope event types. Event store: {EventStore}, namespace: {Namespace}, event sequence: {EventSequenceId}, from sequence number: {FromEventSequenceNumber}, using stored-definition scope: {UsingStoredDefinition}, wildcard scope: {IsWildcard}, reader-scope event types: [{EventTypes}]")]
    internal static partial void CatchUpPreparedNoSteps(
        this ILogger<IJob> logger,
        int keysEnumerated,
        int failedKeysSkipped,
        int eventTypeCount,
        string eventStore,
        string @namespace,
        EventSequenceId eventSequenceId,
        EventSequenceNumber fromEventSequenceNumber,
        bool usingStoredDefinition,
        bool isWildcard,
        string eventTypes);

    [LoggerMessage(LogLevel.Warning, "{JobName} prepared no job steps, so the job concludes without doing any work")]
    internal static partial void NoJobStepsPrepared(this ILogger<IJob> logger, string jobName);

    [LoggerMessage(LogLevel.Warning, "Recovery of failed partition '{Partition}' handled no events but there are still events from sequence number {FromSequenceNumber} to handle. Keeping the partition failed rather than clearing it without running the handler")]
    internal static partial void NotClearingFailedPartitionWithEventsLeftToHandle(this ILogger<IJob> logger, Key partition, EventSequenceNumber fromSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Clearing failed partition '{Partition}' without running the handler - there is no event from sequence number {FromSequenceNumber} left to handle, so the failure record is stale")]
    internal static partial void ClearingFailedPartitionWithNothingLeftToHandle(this ILogger<IJob> logger, Key partition, EventSequenceNumber fromSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Could not check whether failed partition '{Partition}' has events from sequence number {FromSequenceNumber} left to handle. Keeping the partition failed")]
    internal static partial void FailedCheckingForEventsLeftToHandle(this ILogger<IJob> logger, Exception exception, Key partition, EventSequenceNumber fromSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Could not read the tail of the event sequence for failed partition '{Partition}'. Sequence number {FromSequenceNumber} will not be reported as handled")]
    internal static partial void FailedReadingTailForRetriedPartition(this ILogger<IJob> logger, Exception exception, Key partition, EventSequenceNumber fromSequenceNumber);

    [LoggerMessage(LogLevel.Information, "Clearing failed partition '{Partition}' - every event up to sequence number {LastScannedEventSequenceNumber} is excluded by the observer's filters, so there is nothing for the handler up to there")]
    internal static partial void ClearingFailedPartitionWithOnlyExcludedEvents(this ILogger<IJob> logger, Key partition, EventSequenceNumber lastScannedEventSequenceNumber);
}
