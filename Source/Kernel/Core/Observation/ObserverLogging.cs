// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ObserverLogMessages
{
    [LoggerMessage(LogLevel.Information, "New client {ObserverType} observer '{ObserverId}' saved its initial position {StartPosition} with sequence tail {Tail}")]
    internal static partial void ObserverFirstPositioned(this ILogger<Observer> logger, ObserverId observerId, ObserverType observerType, ulong startPosition, ulong tail);

    [LoggerMessage(LogLevel.Debug, "Skipped the initial-position tail read for observer '{ObserverId}' (time limit: {Limit})")]
    internal static partial void InitialPositionTailReadSkipped(this ILogger<Observer> logger, ObserverId observerId, TimeSpan limit, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Replay of partition {Partition} did not run; releasing the partition so catch-up takes over")]
    internal static partial void OwnerlessReplayDidNotRun(this ILogger<Observer> logger, Key partition);

    [LoggerMessage("The replay start answer for observer {ObserverKey}, partition {Partition}, epoch {Epoch} was lost; no stored job is known to belong to it yet and the partition stays held")]
    internal static partial void ReplayStartAnswerLost(this ILogger<Observer> logger, LogLevel level, ObserverKey observerKey, Key partition, ulong? epoch);

    [LoggerMessage("Partition {Partition} stays held for a replay no job owns ({Reason})")]
    internal static partial void KeepingOwnerlessReplayHold(this ILogger<Observer> logger, LogLevel level, Key partition, string reason);

    [LoggerMessage("Partition {Partition} stays held for a replay no job owns, because a definition can not be read")]
    internal static partial void KeepingReplayHoldWithUnreadableDefinition(this ILogger<Observer> logger, LogLevel level, Key partition);

    [LoggerMessage("Partition {Partition} stays held for a replay no job owns, because the jobs can not be listed")]
    internal static partial void KeepingReplayHoldWithoutJobListing(this ILogger<Observer> logger, LogLevel level, Key partition);

    [LoggerMessage("Could not settle the replay of partition {Partition}; it stays held")]
    internal static partial void OwnerlessReplayRepairFailed(this ILogger<Observer> logger, LogLevel level, Exception exception, Key partition);

    [LoggerMessage(LogLevel.Warning, "Releasing partition {Partition} although read model {ReadModel} is also built by {Other}; held events may be missing. A read model should have one projection or one reducer. If that observer no longer exists in your code, remove that observer explicitly")]
    internal static partial void ReleasingOwnerlessReplayOfSharedReadModel(this ILogger<Observer> logger, Key partition, ReadModelIdentifier readModel, string other);

    [LoggerMessage(LogLevel.Warning, "Partition {Partition} stays held: the read model position of its reducer can not be read. Replay the observer to release it")]
    internal static partial void KeepingReplayHoldWithoutReadablePosition(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "Could not backfill the live handoff after catch-up")]
    internal static partial void LiveHandoffFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Routing the observer from cursor {Cursor} after an unsettled live handoff")]
    internal static partial void LiveHandoffRouting(this ILogger<Observer> logger, EventSequenceNumber cursor);

    [LoggerMessage(LogLevel.Information, "Client subscription for observer '{ObserverKey}' is waiting for the webhook to leave")]
    internal static partial void ClientSubscriptionWaitingForWebhook(this ILogger<Observer> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Stored webhook target violates current policy; Warn mode allows delivery: {Reason}")]
    internal static partial void StoredWebhookTargetWarning(this ILogger<Observer> logger, string reason);

    [LoggerMessage(LogLevel.Warning, "Stored webhook target rejected by current policy; observer remains quarantined: {Reason}")]
    internal static partial void StoredWebhookTargetRejected(this ILogger<Observer> logger, string reason);

    [LoggerMessage(LogLevel.Warning, "Observer {ObserverKey} may have skipped {Count} event(s) of partition {Partition}, first at sequence number {EventSequenceNumber} ({Reason}); its position is {NextEventSequenceNumber}. This is a suspicion, not proof, so investigate first. If a read model is wrong, replay the whole observer: replaying only the partition does not reset it")]
    internal static partial void SuspectedSkippedEvents(this ILogger<Observer> logger, ObserverKey observerKey, int count, Key partition, EventSequenceNumber eventSequenceNumber, SuspectedSkipReason reason, EventSequenceNumber nextEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "{Count} further suspected-skip warnings for observer {ObserverKey} were not logged in the last {Seconds} seconds")]
    internal static partial void SuspectedSkipWarningsSuppressed(this ILogger<Observer> logger, int count, ObserverKey observerKey, int seconds);

    [LoggerMessage(LogLevel.Debug, "Retrying routing after a failed next-event lookup from {NextEventSequenceNumber}")]
    internal static partial void WatchdogRetryingEventLookup(this ILogger<Observer> logger, EventSequenceNumber nextEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Watchdog could not look up the events to route by. Trying again on the next tick")]
    internal static partial void WatchdogRetryingEventLookupFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Subscribing observer")]
    internal static partial void Subscribing(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Trace, "Subscribing observer with {Count} event types: {EventTypes}")]
    internal static partial void SubscribingWithEventTypes(this ILogger<Observer> logger, int count, string eventTypes);

    [LoggerMessage(LogLevel.Information, "Subscribing observer to all event types")]
    internal static partial void SubscribingToAllEvents(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Partition {Partition} failed at {SequenceNumber} ({ErrorType})")]
    internal static partial void PartitionFailed(this ILogger<Observer> logger, Key partition, EventSequenceNumber sequenceNumber, string errorType);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} failed again at {SequenceNumber}, attempt {Attempt}")]
    internal static partial void PartitionFailedAgain(this ILogger<Observer> logger, Key partition, EventSequenceNumber sequenceNumber, int attempt);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} failure details: {ExceptionMessages}. StackTrace: {StackTrace}")]
    internal static partial void PartitionFailureDetails(this ILogger<Observer> logger, Key partition, IEnumerable<string> exceptionMessages, string stackTrace);

    [LoggerMessage(LogLevel.Information, "Catch-up for partition {Partition} from {SequenceNumber} is waiting for the client")]
    internal static partial void PartitionCatchUpWaitingForClient(this ILogger<Observer> logger, Key partition, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Information, "Manual retry overrides deferral for partition {Partition}: {Reason} until {Deadline}")]
    internal static partial void PartitionDeferralOverridden(this ILogger<Observer> logger, Key partition, PartitionDeferralReason reason, DateTimeOffset deadline);

    [LoggerMessage(LogLevel.Information, "Webhook partition {Partition} attempt {Attempt} failed: RetryBackoff until {Deadline}")]
    internal static partial void WebhookRetryScheduled(this ILogger<Observer> logger, Key partition, int attempt, DateTimeOffset deadline);

    [LoggerMessage(LogLevel.Warning, "Webhook partition {Partition} parked after exhausting its retry budget of {Budget}")]
    internal static partial void WebhookRetryBudgetExhausted(this ILogger<Observer> logger, Key partition, TimeSpan budget);

    [LoggerMessage(LogLevel.Debug, "Trying to recover partition {Partition}")]
    internal static partial void TryingToRecoverFailedPartition(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Recovery job for partition {Partition} did not start: {Reason}")]
    internal static partial void FailedPartitionRetryDidNotStart(this ILogger<Observer> logger, Key partition, string reason);

    [LoggerMessage(LogLevel.Warning, "Older failed attempts may be missing for partition {Partition}. Retry starts at the earliest retained position; replay the partition if events were skipped")]
    internal static partial void LegacyRetryStartMayBeIncomplete(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "Partition {Partition} of observer {ObserverId} failed before the upgrade, and an earlier event may be missing from its read model. The retry starts at {SequenceNumber}, so events are not applied twice. Replay the whole observer to be sure that the read model is right")]
    internal static partial void LegacyFailureMayMissEvents(this ILogger<Observer> logger, ObserverId observerId, Key partition, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Skipping recovery of partition {Partition} — already exceeded max retry attempts ({AttemptCount}/{MaxRetryAttempts}). Partition requires manual intervention or server restart to retry")]
    internal static partial void SkippingRecoveryMaxAttemptsExceeded(this ILogger<Observer> logger, Key partition, int attemptCount, int maxRetryAttempts);

    [LoggerMessage(LogLevel.Warning, "Starting recovery for partition {Partition} which has already failed {AttemptCount} times (max {MaxRetryAttempts}). This is a startup retry — the subscriber may be stuck")]
    internal static partial void StartingRecoveryWithExistingAttempts(this ILogger<Observer> logger, Key partition, int attemptCount, int maxRetryAttempts);

    [LoggerMessage(LogLevel.Warning, "Partition {Partition} has exceeded maximum retry attempts and is being quarantined. Manual intervention required to resume processing.")]
    internal static partial void QuarantiningFailedPartition(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Reactivation of the retired webhook deferred; retry in {Delay}")]
    internal static partial void WebhookReactivationDeferred(this ILogger<Observer> logger, TimeSpan delay);

    [LoggerMessage(LogLevel.Warning, "Observer is quarantined. Automatic retries and catch-up are paused until quarantine is cleared.")]
    internal static partial void ObserverQuarantined(this ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Observer failed partition count threshold reached ({FailedPartitionCount}/{Threshold}). Transitioning observer to quarantined state.")]
    internal static partial void ObserverFailedPartitionCountThresholdReached(this ILogger<Observer> logger, int failedPartitionCount, int threshold);

    [LoggerMessage(LogLevel.Warning, "Observer failed partition percentage threshold exceeded ({FailedPartitionPercentage:P2} > {Threshold:P2}). Transitioning observer to quarantined state.")]
    internal static partial void ObserverFailedPartitionPercentageThresholdExceeded(this ILogger<Observer> logger, double failedPartitionPercentage, double threshold);

    [LoggerMessage(LogLevel.Debug, "Skipping failed partition recovery because observer is quarantined")]
    internal static partial void SkippingFailedPartitionRecoveryBecauseObserverIsQuarantined(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Skipping failed partition recovery because observer is not subscribed")]
    internal static partial void SkippingFailedPartitionRecoveryBecauseObserverIsNotSubscribed(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Deferring recovery of {Count} failed partition(s) to a later turn so other calls can reach the observer")]
    internal static partial void DeferringRecoveryOfFailedPartitions(this ILogger<Observer> logger, int count);

    [LoggerMessage(LogLevel.Debug, "Deferring recovery of failed partitions while the silo's subscription admission is fully taken")]
    internal static partial void DeferringRecoveryOfFailedPartitionsForAdmission(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Could not start recovery of failed partition {Partition}; it is tried again in a later turn")]
    internal static partial void CouldNotStartRecoveryOfFailedPartition(this ILogger<Observer> logger, Exception exception, Key partition);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} is left to the catch-up walking every partition, which delivers its new events")]
    internal static partial void CatchUpWalkCoversNewEvents(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Waiting for {Count} live deliveries to settle before choosing where catch-up starts")]
    internal static partial void WaitingForLiveDeliveriesBeforeCatchUp(this ILogger<Observer> logger, int count);

    [LoggerMessage(LogLevel.Information, "Skipping catch-up because observer is replaying")]
    internal static partial void SkippingCatchUpBecauseObserverIsReplaying(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Waiting for catch-up handover to finish routing before replaying")]
    internal static partial void WaitingForCatchUpHandoverBeforeReplay(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Replay was allowed but the observer did not enter replay")]
    internal static partial void ReplayTransitionDidNotTakeEffect(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Replay for definition change was refused: {Reason}")]
    internal static partial void DefinitionChangeReplayRefused(this ILogger<Observer> logger, string reason);

    [LoggerMessage(LogLevel.Warning, "Released a refused replay without starting a replay job: {Reason}")]
    internal static partial void ReleasedRefusedReplayStart(this ILogger<Observer> logger, Exception? exception, string reason);

    [LoggerMessage(LogLevel.Warning, "Starting the requested replay was refused and the replay is still waiting: {Reason}")]
    internal static partial void WaitingReplayStartRefused(this ILogger<Observer> logger, Exception? exception, string reason);

    [LoggerMessage(LogLevel.Debug, "Skipping partition catch-up because observer is replaying")]
    internal static partial void SkippingPartitionCatchUpBecauseObserverIsReplaying(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Skipping partition replay because observer is already performing a full replay")]
    internal static partial void SkippingPartitionReplayBecauseObserverIsReplaying(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Attempting to replay partition {Partition} to event sequence number {ToEventSequenceNumber}")]
    internal static partial void AttemptReplayPartition(this ILogger<Observer> logger, Key partition, EventSequenceNumber toEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Could not read failed event {SequenceNumber} for partition {Partition} while completing replay; keeping the partition failed")]
    internal static partial void FailedLookingUpReplayFailure(this ILogger<Observer> logger, Exception exception, Key partition, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Finished replay for partition {Partition}")]
    internal static partial void FinishedReplayForPartition(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "Restored the retry reminders of {Count} failed partitions whose follow-up write was lost")]
    internal static partial void FailedPartitionRetryWakeupsRestored(this ILogger<Observer> logger, int count);

    [LoggerMessage(LogLevel.Warning, "Did not store a failure of partition {Partition} at event sequence number {EventSequenceNumber} for observer {ObserverId}, because the definition of the observer has moved to another event sequence")]
    internal static partial void FailureNotStoredForMovedDefinition(this ILogger<Observer> logger, Key partition, EventSequenceNumber eventSequenceNumber, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Could not confirm the write of a retry wakeup or retry token for failed partition episode {Episode}: {ErrorType}")]
    internal static partial void RetryWakeupWriteFailed(this ILogger<Observer> logger, FailedPartitionId episode, string errorType);

    [LoggerMessage(LogLevel.Warning, "Observer {ObserverId} position {Cursor} is ahead of the confirmed tail {ConfirmedTail} of event sequence {EventSequenceId}; expected next {ExpectedNext}. Holding delivery in quarantine; the log may have been restored or truncated. Clear the quarantine to continue from {ExpectedNext}, then replay if the sink reflects events no longer in the log")]
    internal static partial void CursorAheadOfConfirmedTail(this ILogger<Observer> logger, ObserverId observerId, EventSequenceId eventSequenceId, EventSequenceNumber cursor, EventSequenceNumber confirmedTail, EventSequenceNumber expectedNext);

    [LoggerMessage(LogLevel.Warning, "Could not read the tail of the event sequence to confirm the position {Cursor} of observer {ObserverId}; continuing unchanged")]
    internal static partial void CursorAgainstTailUnconfirmed(this ILogger<Observer> logger, Exception exception, EventSequenceNumber cursor, ObserverId observerId);

    [LoggerMessage(LogLevel.Warning, "Quarantine cleared: moved the position of the observer from {Cursor} back to {ExpectedNext} after the event log")]
    internal static partial void CursorAheadOfTailAcknowledged(this ILogger<Observer> logger, EventSequenceNumber cursor, EventSequenceNumber expectedNext);

    [LoggerMessage(LogLevel.Debug, "Failing partition {Partition} has successfully recovered")]
    internal static partial void FailingPartitionRecovered(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Failing partition {Partition} was not recovered. Scheduling another retry")]
    internal static partial void FailingPartitionNotRecovered(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Recovery of failing partition {Partition} deferred to partition replay")]
    internal static partial void RecoveryDeferredToPartitionReplay(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Keeping the failure of partition {Partition}; the retry that succeeded was started for an earlier failure and does not cover it")]
    internal static partial void OutdatedRetryDidNotRecoverPartition(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Retrying partition {Partition} from event {EventSequenceNumber}; the event was not delivered, and the retry would have started after it")]
    internal static partial void RetryingFromDiscardedDelivery(this ILogger<Observer> logger, Key partition, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Could not store that the retry of partition {Partition} starts from the undelivered event {EventSequenceNumber}: {ErrorType}; the next repair tries again")]
    internal static partial void RetryFromDiscardedDeliveryNotStored(this ILogger<Observer> logger, Key partition, EventSequenceNumber eventSequenceNumber, string errorType);

    [LoggerMessage(LogLevel.Debug, "Failing partition {Partition} has partially recovered. Last successfully handled event was {LastEventSequenceNumber}")]
    internal static partial void FailingPartitionPartiallyRecovered(this ILogger<Observer> logger, Key partition, EventSequenceNumber lastEventSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} successfully caught up to event sequence number {EventSequenceNumber}")]
    internal static partial void PartitionCaughtUp(this ILogger<Observer> logger, Key partition, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Resuming catchup for partition {Partition} starting from event sequence number {EventSequenceNumber}")]
    internal static partial void StartingCatchUpForPartition(this ILogger<Observer> logger, Key partition, EventSequenceNumber eventSequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Observer is not subscribed, ignoring handling of event")]
    internal static partial void ObserverIsNotSubscribed(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Observer is not active, ignoring handling of event")]
    internal static partial void ObserverIsNotActive(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Partition '{Partition}' is in a failed state, ignoring handling of event")]
    internal static partial void PartitionIsFailed(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Observer is preparing catchup, ignoring handling of event")]
    internal static partial void ObserverIsPreparingCatchup(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} is replaying events and cannot accept new events to handle")]
    internal static partial void PartitionReplayingCannotHandleNewEvents(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} is catching up events and cannot accept new events to handle")]
    internal static partial void PartitionCatchingUpCannotHandleNewEvents(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Error, "The catch-up of partition {Partition} has no outstanding job and no reliable position to continue from (its claim names {ClaimPosition}, which can be too late). The partition is recorded as failed; replay it to handle all its events")]
    internal static partial void OwnerlessCatchUpHasNoReliablePosition(this ILogger<Observer> logger, Key partition, EventSequenceNumber claimPosition);

    [LoggerMessage(LogLevel.Warning, "Keeping {Held} partitions held for a catch-up without an outstanding job, because what they have to continue from could not be read. The next routing tries again")]
    internal static partial void KeepingOwnerlessCatchUpHolds(this ILogger<Observer> logger, int held);

    [LoggerMessage(LogLevel.Warning, "Settling partitions held for a catch-up without an outstanding job failed. They stay held and the next routing tries again")]
    internal static partial void SettlingOwnerlessCatchUpsFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Observer {ObserverId} releases partition {Partition}, which its observer-wide catch-up had registered, because that catch-up has no outstanding job. Catch-up starts again from the shared cursor; events of the partition before that cursor that were not handled are not delivered")]
    internal static partial void ReleasingHoldRegisteredByObserverCatchUp(this ILogger<Observer> logger, ObserverId observerId, Key partition);

    [LoggerMessage(LogLevel.Warning, "Could not read job {JobId} that replayed partition {Partition}, so the partition stays failed. Replay it again")]
    internal static partial void FailedReadingReplayJobForFailureWithoutPosition(this ILogger<Observer> logger, Exception exception, Key partition, JobId jobId);

    [LoggerMessage(LogLevel.Warning, "The replay did not prove coverage of the current failure for partition {Partition}. The partition stays failed and needs another full replay")]
    internal static partial void PartitionNeedsAnotherFullReplay(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "Partition {Partition} was replayed but stays failed, because events it missed earlier can be absent from its read model and this replay did not prove that it was rebuilt. Replay the whole observer to clear the failure")]
    internal static partial void PartitionNeedsReplayOfTheWholeObserver(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Partition {Partition} is not starting catch up job because it is a failing partition")]
    internal static partial void PartitionToCatchUpIsFailing(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Warning, "While evaluating whether Partition {Partition} needs catchup for observer {ObserverKey}, the last handled event was unavailable. This could indicate that the event sequence is in a broken state")]
    internal static partial void LastHandledEventForPartitionUnavailable(this ILogger<Observer> logger, Key partition, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Could not look up the events of the registered event types while evaluating whether Partition {Partition} needs catchup")]
    internal static partial void CouldNotLookUpRegisteredEventsForPartitionCatchUp(this ILogger<Observer> logger, Exception exception, Key partition);

    [LoggerMessage(LogLevel.Debug, "Last handled event reported is not an actual value")]
    internal static partial void LastHandledEventIsNotActualValue(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Trace, "Entering catchup state")]
    internal static partial void Entering(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "Existing catch up job running, will let it finish")]
    internal static partial void FinishingExistingCatchUpJob(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "Existing catch up job found - resuming")]
    internal static partial void ResumingCatchUpJob(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "Start new catch up job from event sequence number {EventSequenceNumber} for observer {ObserverKey}")]
    internal static partial void StartCatchUpJob(this ILogger<Observer> logger, EventSequenceNumber eventSequenceNumber, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Information, "Observer {ObserverKey} activation {ActivationId} applied catch-up job {JobId}: cursor {PreviousCursor} -> {NextCursor}, last handled {LastHandled}, last scanned {LastScanned}")]
    internal static partial void CatchUpCursorApplied(this ILogger<Observer> logger, ObserverKey observerKey, ActivationId? activationId, JobId jobId, EventSequenceNumber previousCursor, EventSequenceNumber nextCursor, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned);

    [LoggerMessage(LogLevel.Warning, "Starting the replay of observer {ObserverKey} failed, but its job may exist. The observer continues as replaying, and the replay covers what a concluded catch-up left")]
    internal static partial void AdoptingUnconfirmedReplay(this ILogger<Observer> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Could not look up the replay job of observer {ObserverKey} after its start failed")]
    internal static partial void UnconfirmedReplayLookupFailed(this ILogger<Observer> logger, ObserverKey observerKey, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Catch-up job {JobId} for observer {ObserverKey} was not found at conclusion; catch-up will restart")]
    internal static partial void CatchUpConclusionJobNotFound(this ILogger<Observer> logger, JobId jobId, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Catch-up job {JobId} for observer {ObserverKey} did not record its incomplete partitions")]
    internal static partial void CatchUpConclusionHasNoIncompletePartitions(this ILogger<Observer> logger, JobId jobId, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Information, "Catch-up job {JobId} for observer {ObserverKey} is no longer stored; continuing from the current cursor")]
    internal static partial void TerminalCatchUpNotFound(this ILogger<Observer> logger, JobId jobId, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Could not recover terminal catch-up job {JobId} for observer {ObserverKey}; keeping the catch-up holds")]
    internal static partial void TerminalCatchUpRecoveryFailed(this ILogger<Observer> logger, JobId jobId, ObserverKey observerKey, Exception exception);

    [LoggerMessage(LogLevel.Warning, "No catch-up job took ownership of the preparation - clearing it rather than waiting for a job that will never report")]
    internal static partial void NoCatchUpJobTookOwnership(this ILogger logger);

    [LoggerMessage(LogLevel.Debug, "Adopting catch-up job {JobId} acquired by a catch-up already in flight rather than starting another")]
    internal static partial void AdoptingPendingCatchUpJob(this ILogger<Observer> logger, JobId jobId);
    [LoggerMessage(LogLevel.Trace, "Registering partitions that are catching up")]
    internal static partial void RegisteringCatchingUpPartitions(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Refused the delivery scope of catch-up job {JobId} started under claim epoch {JobEpoch}. The observer-wide claim is held by {Holder} under epoch {ClaimEpoch}, attached to job {AttachedJob}.")]
    internal static partial void CatchUpRegistrationRefused(this ILogger<Observer> logger, JobId jobId, ulong? jobEpoch, ClaimHolderKind? holder, ulong? claimEpoch, JobId? attachedJob);

    [LoggerMessage(LogLevel.Warning, "Waiting for running catch-up job {JobId} to end, although what it reports is ignored. The observer-wide claim is held under epoch {ClaimEpoch}, attached to job {AttachedJob}, and no running catch-up job that can own it was found.")]
    internal static partial void WaitingForSupersededCatchUpJob(this ILogger<Observer> logger, JobId jobId, ulong? claimEpoch, JobId? attachedJob);

    [LoggerMessage(LogLevel.Critical, "Observer failed for unknown reasons after handling events")]
    internal static partial void ObserverFailedForUnknownReasonsAfterHandlingEvents(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Observer state write ({Cause}) did not complete within {Bound}; the activation stops writing and deactivates so its state is reloaded from storage")]
    internal static partial void ObserverStateWriteStalled(this ILogger<Observer> logger, ObserverStateWriteCause cause, TimeSpan bound);

    [LoggerMessage(LogLevel.Debug, "Observer is replaying. Transitioning to replay state.")]
    internal static partial void Replaying(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Observer needs to replay. Transitioning to replay state.")]
    internal static partial void NeedsToReplay(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that client {ConnectionId} is no longer connected. Unsubscribing observer (observer {ObserverId}, event store {EventStore}, namespace {Namespace}).")]
    internal static partial void WatchdogClientDisconnected(this ILogger<Observer> logger, ConnectionId connectionId, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that client instance {ConnectionId} is no longer connected. Removing it from the fan out targets.")]
    internal static partial void WatchdogClientInstanceDisconnected(this ILogger<Observer> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Information, "The client {ConnectionId} that was superseded by a later registration is no longer connected. Dropping its registration.")]
    internal static partial void SupersededClientDisconnected(this ILogger<Observer> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Information, "The client {ConnectionId} that was superseded by a later registration is connected but no longer observes. Dropping its registration.")]
    internal static partial void SupersededClientStoppedObserving(this ILogger<Observer> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "Could not ask whether the client {ConnectionId} still observes. It is taken to observe.")]
    internal static partial void AskingWhetherClientStoppedObservingFailed(this ILogger<Observer> logger, Exception exception, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Debug, "Client {ConnectionId} disconnected; subscribed to {SubscribedConnectionIds}: {Outcome}")]
    internal static partial void ClientDisconnectedFromObserver(this ILogger<Observer> logger, ConnectionId connectionId, string subscribedConnectionIds, string outcome);

    [LoggerMessage(LogLevel.Debug, "Observer unsubscribed; it is now disconnected and receives no events until a client subscribes again")]
    internal static partial void Unsubscribed(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Debug, "Observer deactivating ({ReasonCode}: {ReasonDescription})")]
    internal static partial void Deactivating(this ILogger<Observer> logger, DeactivationReasonCode reasonCode, string reasonDescription);

    [LoggerMessage(LogLevel.Warning, "Observer deactivation did not finish before the runtime stopped waiting for it; the remaining teardown was abandoned")]
    internal static partial void DeactivationOutlivedItsTimeout(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Activation of observer {ObserverId} was cancelled by the runtime after {Elapsed}; the last step it completed was '{LastStep}' (event store {EventStore}, namespace {Namespace}, event sequence {EventSequenceId})")]
    internal static partial void ActivationCancelled(this ILogger<Observer> logger, ObserverId observerId, TimeSpan elapsed, string lastStep, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Information, "Restoring the subscription of client {ConnectionId}, which this observer activation does not know about")]
    internal static partial void RestoringClientSubscription(this ILogger<Observer> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Information, "The stored subscription may have been replaced by a later one, so the observer does not resume from it and waits to be subscribed again")]
    internal static partial void DurableSubscriptionIsOutdated(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "The client that owned the subscription has left. Handing the observer over to the superseded client {ConnectionId} that is still connected.")]
    internal static partial void PromotingSupersededClient(this ILogger<Observer> logger, ConnectionId connectionId);

    [LoggerMessage(LogLevel.Warning, "Handing the observer over to the superseded client {ConnectionId} failed. Trying the next registration, or unsubscribing when none is left.")]
    internal static partial void PromotingSupersededClientFailed(this ILogger<Observer> logger, ConnectionId connectionId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Client instance {ConnectionId} reported disconnected while handling partition {Partition}. Retrying with the remaining instances.")]
    internal static partial void ClientInstanceDisconnectedRetryingWithRemaining(this ILogger<Observer> logger, ConnectionId connectionId, Key partition);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that the replay job is missing while observer is in replaying state. Re-routing observer (observer {ObserverId}, event store {EventStore}, namespace {Namespace}).")]
    internal static partial void WatchdogReplayJobMissing(this ILogger<Observer> logger, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Delivering a page of {EventCount} events across {PartitionCount} partitions")]
    internal static partial void DeliveringPage(this ILogger<Observer> logger, int eventCount, int partitionCount);

    [LoggerMessage(LogLevel.Warning, "Replay job restarted {Attempts} times without a live job in between. The next restart is held back for {Delay}.")]
    internal static partial void WatchdogRestartingReplayWithBackoff(this ILogger<Observer> logger, int attempts, TimeSpan delay);

    [LoggerMessage(LogLevel.Error, "The replay of observer {ObserverId} (event store {EventStore}, namespace {Namespace}) failed. Failed replays in a row: {Count}, the last one in job {JobId}: {Reason} The observer handles no live events meanwhile. The next replay starts at {NextReplay} at the earliest; to start it sooner, replay the observer.")]
    internal static partial void ReplayFailedAndObserverIsHeld(this ILogger<Observer> logger, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace, int count, JobId jobId, string reason, string nextReplay);

    [LoggerMessage(LogLevel.Warning, "Could not read the failed replays of the observer. The next replay is held back only for the restarts this activation remembers.")]
    internal static partial void FailedReplaysNotRead(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that the catch-up job is missing while observer has catching-up partitions. Re-routing observer (observer {ObserverId}, event store {EventStore}, namespace {Namespace}).")]
    internal static partial void WatchdogCatchupJobMissing(this ILogger<Observer> logger, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Watchdog could not look up the next relevant event from {NextEventSequenceNumber}: {Error}. Keeping the observer position unchanged until the next check.")]
    internal static partial void WatchdogNextEventLookupFailed(this ILogger<Observer> logger, EventSequenceNumber nextEventSequenceNumber, GetSequenceNumberError error);

    [LoggerMessage(LogLevel.Warning, "Watchdog could not check whether events were missed. Checking again on the next tick.")]
    internal static partial void WatchdogMissedEventsCheckFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Watchdog fast-forwarding NextEventSequenceNumber from {NextEventSequenceNumber} to tail {TailEventSequenceNumber} because there are no relevant events in that range.")]
    internal static partial void WatchdogFastForwardingNextEventSequenceNumber(this ILogger<Observer> logger, EventSequenceNumber nextEventSequenceNumber, EventSequenceNumber tailEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that the observer is behind from {NextEventSequenceNumber} but no longer subscribed on its appended-events queue. Re-routing observer (observer {ObserverId}, event store {EventStore}, namespace {Namespace}).")]
    internal static partial void WatchdogRescuingStrandedObserver(this ILogger<Observer> logger, EventSequenceNumber nextEventSequenceNumber, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "A silo left the cluster and the appended-events queue no longer holds the live subscription of the observer at {NextEventSequenceNumber}. Re-routing observer (observer {ObserverId}, event store {EventStore}, namespace {Namespace}).")]
    internal static partial void RestoringLiveSubscriptionAfterSiloDeparture(this ILogger<Observer> logger, EventSequenceNumber nextEventSequenceNumber, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that the observer is preparing catch-up with no catch-up job to finish the preparation. Clearing the preparation and re-routing observer (observer {ObserverId}, event store {EventStore}, namespace {Namespace}).")]
    internal static partial void WatchdogRescuingStrandedCatchupPreparation(this ILogger<Observer> logger, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Error, "Observer has failed to recover from a stranded catch-up preparation {Attempts} times in a row (max {MaxAttempts}). Quarantining the observer - starting a catch-up job is repeatedly failing for a reason retrying again is not expected to fix. Manual intervention required to resume processing.")]
    internal static partial void GivingUpOnCatchupPreparationRecovery(this ILogger<Observer> logger, int attempts, int maxAttempts);

    [LoggerMessage(LogLevel.Warning, "Watchdog detected that recovering the observer after its quarantine ended never settled. Retrying the recovery (attempt {Attempt}, max {MaxAttempts}).")]
    internal static partial void WatchdogRetryingRecoveryAfterQuarantine(this ILogger<Observer> logger, int attempt, int maxAttempts);

    [LoggerMessage(LogLevel.Warning, "Retrying the recovery of the observer after its quarantine ended failed. The watchdog retries it again on its next check.")]
    internal static partial void RetryingRecoveryAfterQuarantineFailed(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Observer has failed to recover after its quarantine ended {Attempts} times in a row (max {MaxAttempts}). Quarantining the observer again. Manual intervention required to resume processing.")]
    internal static partial void GivingUpOnRecoveryAfterQuarantine(this ILogger<Observer> logger, int attempts, int maxAttempts);

    [LoggerMessage(LogLevel.Debug, "Skipping failed partition recovery for partition {Partition} because it could not be found among the observer's failed partitions")]
    internal static partial void SkippingFailedPartitionRecoveryBecausePartitionNotFound(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Skipping failed partition recovery for partition {Partition} because the partition itself is quarantined")]
    internal static partial void SkippingFailedPartitionRecoveryBecausePartitionIsQuarantined(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Clearing quarantine of partition {Partition} and resetting its retry budget by operator request")]
    internal static partial void ClearingPartitionQuarantine(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Not clearing quarantine of partition {Partition} because it is not a failed partition")]
    internal static partial void SkippingClearPartitionQuarantineBecausePartitionNotFound(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Debug, "Not clearing quarantine of partition {Partition} because it is not quarantined")]
    internal static partial void SkippingClearPartitionQuarantineBecausePartitionNotQuarantined(this ILogger<Observer> logger, Key partition);

    [LoggerMessage(LogLevel.Information, "Clearing {Count} failed partition(s) for observer by operator request")]
    internal static partial void ClearingFailedPartitions(this ILogger<Observer> logger, int count);

    [LoggerMessage(LogLevel.Information, "Removing observer by operator request - unsubscribing, stopping its jobs and deactivating it")]
    internal static partial void RemovingObserver(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "Pruned {Count} recommendation(s) for the removed observer")]
    internal static partial void PrunedIgnoredRecommendations(this ILogger<Observer> logger, int count);

    [LoggerMessage(LogLevel.Information, "Retiring observer - unsubscribing, discarding its failed partitions and clearing its alerts as removed while retaining quarantine")]
    internal static partial void RetiringObserver(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Replay could not prepare its job steps; quarantining the observer with the replay pending until the quarantine is cleared")]
    internal static partial void ReplayStepsCouldNotBePrepared(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "Replay was cancelled before it was promoted; the observer keeps the position it had before the replay")]
    internal static partial void ReplayWasCancelled(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "Catch-up concluded without moving the observer while events of its types exist from {Next}. Retry {Attempt} in {Delay}")]
    internal static partial void RetryingStaleCatchUp(this ILogger<Observer> logger, EventSequenceNumber next, int attempt, TimeSpan delay);

    [LoggerMessage(LogLevel.Information, "Short catch-up retries exhausted after {Attempts} attempts while events of the observer's types exist from {Next}. Falling back to the zero-work backoff")]
    internal static partial void StaleCatchUpRetriesExhausted(this ILogger<Observer> logger, int attempts, EventSequenceNumber next);

    [LoggerMessage(LogLevel.Warning, "Could not look up events of the observer's types from {Next} after a catch-up that moved nothing. Using the zero-work backoff")]
    internal static partial void CatchUpEventLookupFailed(this ILogger<Observer> logger, EventSequenceNumber next, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Looking up events of the observer's types from {Next} after a catch-up that moved nothing failed with {Error}. Using the zero-work backoff")]
    internal static partial void CatchUpEventLookupErrored(this ILogger<Observer> logger, EventSequenceNumber next, GetSequenceNumberError error);

    [LoggerMessage(LogLevel.Information, "The appended events queue no longer holds the subscription, and catch-up already retried from {Next} without moving. The subscription is restored when the catch-up is retried")]
    internal static partial void KeepingCatchUpBackoffWithoutQueueSubscription(this ILogger<Observer> logger, EventSequenceNumber next);

    [LoggerMessage(LogLevel.Warning, "A catch-up job concluded without moving the observer forward ({ConsecutiveLaps} in a row)")]
    internal static partial void CatchUpProducedNoWork(this ILogger<Observer> logger, int consecutiveLaps);

    [LoggerMessage(LogLevel.Information, "Catch-up backoff after catch-up jobs that produced no work has elapsed. Routing the observer again")]
    internal static partial void CatchUpBackoffElapsed(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Warning, "Observer '{ObserverId}' moved from event sequence '{KeyEventSequenceId}' to '{DefinitionEventSequenceId}'. The old activation relinquishes ownership and deactivates")]
    internal static partial void LostOwnershipToAnotherEventSequence(this ILogger<Observer> logger, ObserverId observerId, EventSequenceId keyEventSequenceId, EventSequenceId definitionEventSequenceId);

    [LoggerMessage(LogLevel.Information, "Reactor '{ObserverId}' left the inbox of its own event store for the event log. In namespace '{Namespace}' it starts at the event-log tail {Tail}; the history is skipped")]
    internal static partial void PositionedReactorAtLogTail(this ILogger<Observer> logger, ObserverId observerId, EventStoreNamespaceName @namespace, EventSequenceNumber tail);

    [LoggerMessage(LogLevel.Warning, "Observer '{ObserverId}' was activated on event sequence '{KeyEventSequenceId}', but it observes event sequence '{DefinitionEventSequenceId}'. The activation stays inert and persists nothing")]
    internal static partial void ActivatedOnAnotherEventSequence(this ILogger<Observer> logger, ObserverId observerId, EventSequenceId keyEventSequenceId, EventSequenceId definitionEventSequenceId);

    [LoggerMessage(LogLevel.Information, "Resuming stalled observer job {JobId} of type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}' ({ConcludedSteps} of {TotalSteps} steps concluded)")]
    internal static partial void ResumingStalledObserverJob(
        this ILogger<Observer> logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        int? concludedSteps,
        int? totalSteps);

    [LoggerMessage(LogLevel.Warning, "Stalled observer job {JobId} can never be resumed (its steps were stopped and the job still reads as running); stopping it so the observer can start a new one. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void StoppingObserverJobThatCannotBeResumed(
        this ILogger<Observer> logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Debug, "Stalled observer job {JobId} was not resumed: {Reason}. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void StalledObserverJobNotResumed(
        this ILogger<Observer> logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        string reason);

    [LoggerMessage(LogLevel.Debug, "Stalled observer job {JobId} is no longer running. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void StalledObserverJobNoLongerRunning(
        this ILogger<Observer> logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Resuming stalled observer job {JobId} failed; retrying on the next watchdog tick. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void ResumingStalledObserverJobWillRetry(
        this ILogger<Observer> logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Resuming stalled observer job {JobId} failed. Job type '{JobType}' for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void ResumingStalledObserverJobFailed(
        this ILogger<Observer> logger,
        JobId jobId,
        JobType jobType,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        Exception exception);

    [LoggerMessage(LogLevel.Warning, "Looking for stalled observer jobs failed for observer '{ObserverId}' in event store '{EventStore}', namespace '{Namespace}', event sequence '{EventSequenceId}'")]
    internal static partial void FindingStalledObserverJobsFailed(
        this ILogger<Observer> logger,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not find the rehearsals and branches to replay the observer in after it was replayed")]
    internal static partial void FailedFindingRehearsalsAndBranchesToReplay(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not replay the observer in the rehearsal or branch {Name} after it was replayed in production")]
    internal static partial void FailedReplayingInRehearsalOrBranch(this ILogger<Observer> logger, Exception exception, BranchName name);

    [LoggerMessage(LogLevel.Warning, "The observer refused to replay in {Scoped} after it was replayed in production")]
    internal static partial void ReplayRefusedInRehearsalOrBranch(this ILogger<Observer> logger, EventStoreNamespaceName scoped);

    [LoggerMessage(LogLevel.Information, "The requested replay is refused: the observer is removed, retired, not replayable or not a projection or reducer that could wait")]
    internal static partial void RequestedReplayRefused(this ILogger<Observer> logger);

    [LoggerMessage(LogLevel.Information, "The requested replay is refused, as replaying this observer is not supported")]
    internal static partial void RequestedReplayNotSupported(this ILogger<Observer> logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "The requested replay is stored and waits to start (subscribed: {Subscribed}, quarantined: {Quarantined})")]
    internal static partial void RequestedReplayIsWaiting(this ILogger<Observer> logger, bool subscribed, bool quarantined);

    [LoggerMessage(LogLevel.Warning, "The requested replay of observer {ObserverId} is refused: it could not be stored")]
    internal static partial void RequestedReplayWasNotStored(this ILogger<Observer> logger, ObserverId observerId);
}

internal static class ObserverScopes
{
    internal static IDisposable? BeginObserverKeyScope(this ILogger logger, ObserverKey observerKey) =>
        logger.BeginScope(new
        {
            observerKey.ObserverId,
            observerKey.EventStore,
            observerKey.Namespace,
            observerKey.EventSequenceId
        });

    internal static IDisposable? BeginObserverScope(this ILogger<Observer> logger, ObserverId observerId, ObserverKey observerKey) =>
        logger.BeginScope(new
        {
            ObserverId = observerId,
            observerKey.EventStore,
            observerKey.Namespace,
            observerKey.EventSequenceId
        });
}
