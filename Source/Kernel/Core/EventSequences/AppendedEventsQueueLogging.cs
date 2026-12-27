// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class AppendedEventsQueueLogMessages
{
    [LoggerMessage(LogLevel.Error, "Shutdown deadline passed with {PendingItems} unfinished appended-event batches for {EventSequence}")]
    internal static partial void DrainUnfinished(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, int pendingItems);

    [LoggerMessage(LogLevel.Error, "Failed notifying observers")]
    internal static partial void NotifyingObserversFailed(this ILogger<AppendedEventsQueue> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Dispatching {Count} event(s) {FirstEventSequenceNumber}-{LastEventSequenceNumber} of partition {Partition} to observer {ObserverKey} failed; they may not have been delivered")]
    internal static partial void SuspectedUndeliveredEvents(this ILogger<AppendedEventsQueue> logger, int count, EventSequenceNumber firstEventSequenceNumber, EventSequenceNumber lastEventSequenceNumber, EventSourceId partition, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "{Count} further suspected-undelivered warnings were not logged in the last {Seconds} seconds")]
    internal static partial void SuspectedUndeliveredWarningsSuppressed(this ILogger<AppendedEventsQueue> logger, int count, int seconds);

    [LoggerMessage(LogLevel.Error, "An error occurred while handling appended events in queue. Keep on processing.")]
    internal static partial void QueueHandlerFailed(this ILogger<AppendedEventsQueue> logger, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Appended-events queue is full; spilling {NumberOfObservers} observer(s) to catch-up recovery")]
    internal static partial void SpillingToCatchup(this ILogger<AppendedEventsQueue> logger, int numberOfObservers);

    [LoggerMessage(LogLevel.Warning, "Dispatch to observer {ObserverKey} failed for sequence range {FirstEventSequenceNumber}-{LastEventSequenceNumber}; spilling it to catch-up")]
    internal static partial void DispatchFailedSpillingToCatchup(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey, EventSequenceNumber firstEventSequenceNumber, EventSequenceNumber lastEventSequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Live-start delivery gap for observer {ObserverKey}: cursor {NextEventSequenceNumber}, live range {FirstLiveEventSequenceNumber}-{LastLiveEventSequenceNumber}, missing matching sequence {MissingEventSequenceNumber}; spilling it to catch-up recovery. Queue subscription {SubscriptionIdentity}, eligible live sequences {LiveSequences}")]
    internal static partial void LiveStartDeliveryGap(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey, EventSequenceNumber nextEventSequenceNumber, EventSequenceNumber firstLiveEventSequenceNumber, EventSequenceNumber lastLiveEventSequenceNumber, EventSequenceNumber missingEventSequenceNumber, int subscriptionIdentity, string liveSequences);

    [LoggerMessage(LogLevel.Information, "Observer {ObserverKey} has fallen too far behind on its appended-events queue; spilling it to catch-up recovery")]
    internal static partial void SpillingLaggingObserverToCatchup(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Failed to start catch-up for spilled observer {ObserverKey} (attempt {Attempt}); will retry")]
    internal static partial void SpillCatchupTriggerFailed(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey, int attempt, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Catch-up trigger budget exceeded for spilled observer {ObserverKey}; continuing retries at the capped interval until it starts or the queue is disposed/reset")]
    internal static partial void SpillCatchupTriggerBudgetExceeded(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Queue was disposed before catch-up could be started for spilled observer {ObserverKey}; it stays behind until it re-subscribes or reactivates")]
    internal static partial void SpillCatchupTriggerAbandonedOnDispose(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Debug, "Live backlog for observer {ObserverKey} spans more than {Limit} partition runs; spilling it to catch-up")]
    internal static partial void SpillingFragmentedObserverToCatchup(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey, int limit);

    [LoggerMessage(LogLevel.Warning, "Could not tell observer {ObserverKey} that live delivery of partition {Partition} from event {SequenceNumber} was discarded; catch-up still re-reads from its persisted cursor, but replay the partition if that is past the event")]
    internal static partial void DiscardedLiveDeliveriesNotNotified(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey, Key partition, EventSequenceNumber sequenceNumber, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Live delivery gate is saturated; spilling observer {ObserverKey} to catch-up instead of waiting for a place")]
    internal static partial void SpillingSaturatedObserverToCatchup(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Information, "Stored durable subscriptions of {EventSequence} disagree with the live ones: {StoredNotLive} stored without a live subscription, {LiveNotStored} live without a stored one")]
    internal static partial void DurableSubscriptionsDisagree(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, int storedNotLive, int liveNotStored);

    [LoggerMessage(LogLevel.Warning, "Could not compare the stored durable subscriptions of {EventSequence} with the live ones")]
    internal static partial void DurableSubscriptionCheckFailed(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Observer {ObserverKey} was spilled again while its catch-up was being started; starting catch-up again")]
    internal static partial void CatchupRequestedAgain(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Information, "Keeping {Seeded} dormant subscription(s) of {EventSequence} from the stored durable subscriptions")]
    internal static partial void SeededDormantSubscriptions(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, int seeded);

    [LoggerMessage(LogLevel.Warning, "Could not seed the dormant subscriptions of {EventSequence} from storage; the safety net tries again")]
    internal static partial void SeedingDormantSubscriptionsFailed(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Comparing the cursors of the dormant observers of {EventSequence} with its tail failed; they are woken instead")]
    internal static partial void SafetyNetCheckFailed(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Waking dormant observer {ObserverKey} for its safety net failed; it is tried again at the next interval")]
    internal static partial void SafetyNetWakeFailed(this ILogger<AppendedEventsQueue> logger, ObserverKey observerKey, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Observer {ObserverId} in {EventStore}/{Namespace}/{EventSequenceId} has not advanced from {Cursor} for {StuckFor} although events it observes are waiting; running state {RunningState}, live subscription on queue {LiveSubscribed}, durable subscription {HasDurableSubscription}, catching-up partitions {CatchingUp}, wakes without effect {Wakes}, outstanding jobs {Jobs}")]
    internal static partial void ObserverStuckBehind(
        this ILogger<AppendedEventsQueue> logger,
        ObserverId observerId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        EventSequenceNumber cursor,
        TimeSpan stuckFor,
        ObserverRunningState runningState,
        bool liveSubscribed,
        bool hasDurableSubscription,
        int catchingUp,
        long wakes,
        string jobs);

    [LoggerMessage(LogLevel.Warning, "{Count} further stuck-behind observer warnings for {EventSequence} were suppressed in this safety-net pass")]
    internal static partial void StuckObserverReportsSuppressed(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, int count);

    [LoggerMessage(LogLevel.Debug, "Could not check which observers of {EventSequence} have stopped advancing")]
    internal static partial void StuckObserverCheckFailed(this ILogger<AppendedEventsQueue> logger, EventSequenceKey eventSequence, Exception exception);

    [LoggerMessage(LogLevel.Information, "Requesting disconnected projection subscription reconciliation in {EventStore}/{Namespace}; stuck observers without a live queue subscription: {ObserverIds}")]
    internal static partial void RequestingDisconnectedProjectionRepair(this ILogger<AppendedEventsQueue> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, IReadOnlyList<ObserverId> observerIds);

    [LoggerMessage(LogLevel.Warning, "Request to reconcile disconnected projection subscriptions in {EventStore}/{Namespace} failed")]
    internal static partial void DisconnectedProjectionRepairRequestFailed(this ILogger<AppendedEventsQueue> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
