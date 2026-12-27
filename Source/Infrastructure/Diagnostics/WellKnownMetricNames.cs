// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// The kernel metric names, each followed by its UCUM unit.
/// </summary>
public static class WellKnownMetricNames
{
    /// <summary>Number of compiled projection graphs retained in the engine cache.</summary>
    public const string ProjectionCachedGraphs = "cratis.chronicle.projection.cached_graphs";

    /// <summary>Unit of <see cref="ProjectionCachedGraphs"/>.</summary>
    public const string ProjectionCachedGraphsUnit = "{graph}";

    /// <summary>Number of projection pipelines retained by the kernel.</summary>
    public const string ProjectionPipelines = "cratis.chronicle.projection.pipelines";

    /// <summary>Unit of <see cref="ProjectionPipelines"/>.</summary>
    public const string ProjectionPipelinesUnit = "{pipeline}";

    /// <summary>Number of projection futures added to storage.</summary>
    public const string ProjectionFuturesStored = "cratis.chronicle.projection.futures.stored";

    /// <summary>Unit of <see cref="ProjectionFuturesStored"/>.</summary>
    public const string ProjectionFuturesStoredUnit = "{future}";

    /// <summary>Number of resolved projection futures removed from storage.</summary>
    public const string ProjectionFuturesResolved = "cratis.chronicle.projection.futures.resolved";

    /// <summary>Unit of <see cref="ProjectionFuturesResolved"/>.</summary>
    public const string ProjectionFuturesResolvedUnit = "{future}";

    /// <summary>Number of projection future key retries against storage.</summary>
    public const string ProjectionFuturesStorageRetries = "cratis.chronicle.projection.futures.storage_retries";

    /// <summary>Unit of <see cref="ProjectionFuturesStorageRetries"/>.</summary>
    public const string ProjectionFuturesStorageRetriesUnit = "{attempt}";

    /// <summary>Number of reads of stored projection futures.</summary>
    public const string ProjectionFuturesListReads = "cratis.chronicle.projection.futures.list_reads";

    /// <summary>Unit of <see cref="ProjectionFuturesListReads"/>.</summary>
    public const string ProjectionFuturesListReadsUnit = "{read}";

    /// <summary>Number of projection future entries returned by list reads.</summary>
    public const string ProjectionFuturesEntriesReturned = "cratis.chronicle.projection.futures.entries_returned";

    /// <summary>Unit of <see cref="ProjectionFuturesEntriesReturned"/>.</summary>
    public const string ProjectionFuturesEntriesReturnedUnit = "{future}";

    /// <summary>Number of pending projection futures at last observation.</summary>
    public const string ProjectionFuturesPending = "cratis.chronicle.projection.futures.pending";

    /// <summary>Unit of <see cref="ProjectionFuturesPending"/>.</summary>
    public const string ProjectionFuturesPendingUnit = "{future}";

    /// <summary>Age of the oldest pending projection future at last observation.</summary>
    public const string ProjectionFuturesOldestPendingAge = "cratis.chronicle.projection.futures.oldest_pending_age";

    /// <summary>Unit of <see cref="ProjectionFuturesOldestPendingAge"/>.</summary>
    public const string ProjectionFuturesOldestPendingAgeUnit = "s";

    /// <summary>Number of later creation-event candidates rejected during parent key resolution.</summary>
    public const string ProjectionFuturesRejectedCreationCandidates = "cratis.chronicle.projection.futures.rejected_creation_candidates";

    /// <summary>Unit of <see cref="ProjectionFuturesRejectedCreationCandidates"/>.</summary>
    public const string ProjectionFuturesRejectedCreationCandidatesUnit = "{candidate}";

    /// <summary>Number of successful observations.</summary>
    public const string ObserverSuccessfulObservations = "cratis.chronicle.observer.successful_observations";

    /// <summary>Unit of <see cref="ObserverSuccessfulObservations"/>.</summary>
    public const string ObserverSuccessfulObservationsUnit = "{observation}";

    /// <summary>Number of failed handling attempts for partitions.</summary>
    public const string ObserverPartitionFailures = "cratis.chronicle.observer.partition_failures";

    /// <summary>Unit of <see cref="ObserverPartitionFailures"/>.</summary>
    public const string ObserverPartitionFailuresUnit = "{failure}";

    /// <summary>Number of successful observer state snapshot saves.</summary>
    public const string ObserverStateWrites = "cratis.chronicle.observer.state_writes";

    /// <summary>Unit of <see cref="ObserverStateWrites"/>.</summary>
    public const string ObserverStateWritesUnit = "{write}";

    /// <summary>Number of direct MongoDB updates to observer state that matched a document.</summary>
    public const string ObserverStateDirectWrites = "cratis.chronicle.observer.state_direct_writes";

    /// <summary>Unit of <see cref="ObserverStateDirectWrites"/>.</summary>
    public const string ObserverStateDirectWritesUnit = "{write}";

    /// <summary>Client observers initially positioned on a sequence with existing events.</summary>
    public const string ObserverFirstPositions = "cratis.chronicle.observer.first_positions";

    /// <summary>Unit of <see cref="ObserverFirstPositions"/>.</summary>
    public const string ObserverFirstPositionsUnit = "{observer}";

    /// <summary>Number of partitions quarantined.</summary>
    public const string ObserverPartitionsQuarantined = "cratis.chronicle.observer.partitions_quarantined";

    /// <summary>Unit of <see cref="ObserverPartitionsQuarantined"/>.</summary>
    public const string ObserverPartitionsQuarantinedUnit = "{partition}";

    /// <summary>Number of partition quarantines cleared.</summary>
    public const string ObserverPartitionQuarantinesCleared = "cratis.chronicle.observer.partition_quarantines_cleared";

    /// <summary>Unit of <see cref="ObserverPartitionQuarantinesCleared"/>.</summary>
    public const string ObserverPartitionQuarantinesClearedUnit = "{partition}";

    /// <summary>Number of observer quarantines.</summary>
    public const string ObserverQuarantines = "cratis.chronicle.observer.quarantines";

    /// <summary>Unit of <see cref="ObserverQuarantines"/>.</summary>
    public const string ObserverQuarantinesUnit = "{quarantine}";

    /// <summary>Number of live events suspected skipped.</summary>
    public const string ObserverSuspectedSkippedEvents = "cratis.chronicle.observer.suspected_skipped_events";

    /// <summary>Unit of <see cref="ObserverSuspectedSkippedEvents"/>.</summary>
    public const string ObserverSuspectedSkippedEventsUnit = "{event}";

    /// <summary>Number of zero-work catch-up jobs.</summary>
    public const string ObserverZeroWorkCatchUps = "cratis.chronicle.observer.zero_work_catch_ups";

    /// <summary>Unit of <see cref="ObserverZeroWorkCatchUps"/>.</summary>
    public const string ObserverZeroWorkCatchUpsUnit = "{catch_up}";

    /// <summary>Number of catch-ups that were deferred instead of starting a catch-up job.</summary>
    public const string ObserverCatchUpDeferrals = "cratis.chronicle.observer.catch_up_deferrals";

    /// <summary>Unit of <see cref="ObserverCatchUpDeferrals"/>.</summary>
    public const string ObserverCatchUpDeferralsUnit = "{catch_up}";

    /// <summary>Number of shadow claim divergences.</summary>
    public const string ObserverClaimDivergences = "cratis.chronicle.observer.claim_divergences";

    /// <summary>Unit of <see cref="ObserverClaimDivergences"/>.</summary>
    public const string ObserverClaimDivergencesUnit = "{divergence}";

    /// <summary>Number of webhook probes scheduled.</summary>
    public const string WebhookProbesScheduled = "cratis.chronicle.webhook.probes_scheduled";

    /// <summary>Unit of <see cref="WebhookProbesScheduled"/>.</summary>
    public const string WebhookProbesScheduledUnit = "{probe}";

    /// <summary>Number of webhook probe attempts.</summary>
    public const string WebhookProbeAttempts = "cratis.chronicle.webhook.probe_attempts";

    /// <summary>Unit of <see cref="WebhookProbeAttempts"/>.</summary>
    public const string WebhookProbeAttemptsUnit = "{probe}";

    /// <summary>Number of failed webhook probes.</summary>
    public const string WebhookProbeFailures = "cratis.chronicle.webhook.probe_failures";

    /// <summary>Unit of <see cref="WebhookProbeFailures"/>.</summary>
    public const string WebhookProbeFailuresUnit = "{probe}";

    /// <summary>Number of successful webhook probes.</summary>
    public const string WebhookProbeSuccesses = "cratis.chronicle.webhook.probe_successes";

    /// <summary>Unit of <see cref="WebhookProbeSuccesses"/>.</summary>
    public const string WebhookProbeSuccessesUnit = "{probe}";

    /// <summary>Number of webhook probes that resumed an observer.</summary>
    public const string WebhookProbeResumes = "cratis.chronicle.webhook.probe_resumes";

    /// <summary>Unit of <see cref="WebhookProbeResumes"/>.</summary>
    public const string WebhookProbeResumesUnit = "{probe}";

    /// <summary>Number of webhook probes deferred.</summary>
    public const string WebhookProbesDeferred = "cratis.chronicle.webhook.probes_deferred";

    /// <summary>Unit of <see cref="WebhookProbesDeferred"/>.</summary>
    public const string WebhookProbesDeferredUnit = "{probe}";

    /// <summary>Number of webhook probes skipped.</summary>
    public const string WebhookProbesSkipped = "cratis.chronicle.webhook.probes_skipped";

    /// <summary>Unit of <see cref="WebhookProbesSkipped"/>.</summary>
    public const string WebhookProbesSkippedUnit = "{probe}";

    /// <summary>Number of webhook probes cancelled.</summary>
    public const string WebhookProbesCancelled = "cratis.chronicle.webhook.probes_cancelled";

    /// <summary>Unit of <see cref="WebhookProbesCancelled"/>.</summary>
    public const string WebhookProbesCancelledUnit = "{probe}";

    /// <summary>Number of webhook circuit openings.</summary>
    public const string WebhookCircuitOpenings = "cratis.chronicle.webhook.circuit_openings";

    /// <summary>Unit of <see cref="WebhookCircuitOpenings"/>.</summary>
    public const string WebhookCircuitOpeningsUnit = "{opening}";

    /// <summary>Number of webhook deliveries deferred by an open circuit.</summary>
    public const string WebhookCircuitRejections = "cratis.chronicle.webhook.circuit_rejections";

    /// <summary>Unit of <see cref="WebhookCircuitRejections"/>.</summary>
    public const string WebhookCircuitRejectionsUnit = "{delivery}";

    /// <summary>Number of events appended.</summary>
    public const string EventSequenceAppendedEvents = "cratis.chronicle.event_sequence.appended_events";

    /// <summary>Unit of <see cref="EventSequenceAppendedEvents"/>.</summary>
    public const string EventSequenceAppendedEventsUnit = "{event}";

    /// <summary>Number of duplicate event sequence numbers.</summary>
    public const string EventSequenceDuplicateSequenceNumbers = "cratis.chronicle.event_sequence.duplicate_sequence_numbers";

    /// <summary>Unit of <see cref="EventSequenceDuplicateSequenceNumbers"/>.</summary>
    public const string EventSequenceDuplicateSequenceNumbersUnit = "{event}";

    /// <summary>Number of appends that reached the sequence number collision limit.</summary>
    public const string EventSequenceNumberCollisionsExhausted = "cratis.chronicle.event_sequence.sequence_number_collisions_exhausted";

    /// <summary>Unit of <see cref="EventSequenceNumberCollisionsExhausted"/>.</summary>
    public const string EventSequenceNumberCollisionsExhaustedUnit = "{append}";

    /// <summary>Number of events that failed to be appended.</summary>
    public const string EventSequenceAppendFailures = "cratis.chronicle.event_sequence.append_failures";

    /// <summary>Unit of <see cref="EventSequenceAppendFailures"/>.</summary>
    public const string EventSequenceAppendFailuresUnit = "{event}";

    /// <summary>Number of constraint violations.</summary>
    public const string EventSequenceConstraintViolations = "cratis.chronicle.event_sequence.constraint_violations";

    /// <summary>Unit of <see cref="EventSequenceConstraintViolations"/>.</summary>
    public const string EventSequenceConstraintViolationsUnit = "{violation}";

    /// <summary>Number of appends whose storage outcome is unknown.</summary>
    public const string EventSequenceUnknownAppendOutcomes = "cratis.chronicle.event_sequence.unknown_append_outcomes";

    /// <summary>Unit of <see cref="EventSequenceUnknownAppendOutcomes"/>.</summary>
    public const string EventSequenceUnknownAppendOutcomesUnit = "{append}";

    /// <summary>Number of constraint indexes currently rebuilding.</summary>
    public const string ConstraintIndexesRebuilding = "cratis.chronicle.constraint_index.rebuilding";

    /// <summary>Unit of <see cref="ConstraintIndexesRebuilding"/>.</summary>
    public const string ConstraintIndexesRebuildingUnit = "{index}";

    /// <summary>Number of ended constraint index rebuilds.</summary>
    public const string ConstraintIndexRebuildEnds = "cratis.chronicle.constraint_index.rebuild_ends";

    /// <summary>Unit of <see cref="ConstraintIndexRebuildEnds"/>.</summary>
    public const string ConstraintIndexRebuildEndsUnit = "{rebuild}";

    /// <summary>Number of failed constraint index updates.</summary>
    public const string ConstraintIndexUpdateFailures = "cratis.chronicle.constraint_index.update_failures";

    /// <summary>Unit of <see cref="ConstraintIndexUpdateFailures"/>.</summary>
    public const string ConstraintIndexUpdateFailuresUnit = "{failure}";

    /// <summary>Number of constraint index events settled with an error.</summary>
    public const string ConstraintIndexSettledErrors = "cratis.chronicle.constraint_index.settled_errors";

    /// <summary>Unit of <see cref="ConstraintIndexSettledErrors"/>.</summary>
    public const string ConstraintIndexSettledErrorsUnit = "{event}";

    /// <summary>Number of constraint index poison events.</summary>
    public const string ConstraintIndexPoisonEvents = "cratis.chronicle.constraint_index.poison_events";

    /// <summary>Unit of <see cref="ConstraintIndexPoisonEvents"/>.</summary>
    public const string ConstraintIndexPoisonEventsUnit = "{event}";

    /// <summary>Number of constraint index repairs.</summary>
    public const string ConstraintIndexRepairs = "cratis.chronicle.constraint_index.repairs";

    /// <summary>Unit of <see cref="ConstraintIndexRepairs"/>.</summary>
    public const string ConstraintIndexRepairsUnit = "{repair}";

    /// <summary>Number of appends refused for pending constraint indexes.</summary>
    public const string ConstraintIndexRefusals = "cratis.chronicle.constraint_index.refusals";

    /// <summary>Unit of <see cref="ConstraintIndexRefusals"/>.</summary>
    public const string ConstraintIndexRefusalsUnit = "{append}";

    /// <summary>Events not yet covered by confirmed constraint updates.</summary>
    public const string ConstraintIndexLag = "cratis.chronicle.constraint_index.lag";

    /// <summary>Unit of <see cref="ConstraintIndexLag"/>.</summary>
    public const string ConstraintIndexLagUnit = "{event}";

    /// <summary>Number of events enqueued.</summary>
    public const string AppendedEventsQueueEnqueuedEvents = "cratis.chronicle.appended_events_queue.enqueued_events";

    /// <summary>Unit of <see cref="AppendedEventsQueueEnqueuedEvents"/>.</summary>
    public const string AppendedEventsQueueEnqueuedEventsUnit = "{event}";

    /// <summary>Number of events handled.</summary>
    public const string AppendedEventsQueueHandledEvents = "cratis.chronicle.appended_events_queue.handled_events";

    /// <summary>Unit of <see cref="AppendedEventsQueueHandledEvents"/>.</summary>
    public const string AppendedEventsQueueHandledEventsUnit = "{event}";

    /// <summary>Number of events with handling failures.</summary>
    public const string AppendedEventsQueueHandlingFailures = "cratis.chronicle.appended_events_queue.handling_failures";

    /// <summary>Unit of <see cref="AppendedEventsQueueHandlingFailures"/>.</summary>
    public const string AppendedEventsQueueHandlingFailuresUnit = "{failure}";

    /// <summary>Number of events spilled to catch-up.</summary>
    public const string AppendedEventsQueueSpilledEvents = "cratis.chronicle.appended_events_queue.spilled_events";

    /// <summary>Unit of <see cref="AppendedEventsQueueSpilledEvents"/>.</summary>
    public const string AppendedEventsQueueSpilledEventsUnit = "{event}";

    /// <summary>Number of spilled catch-up triggers failing after the warning budget.</summary>
    public const string AppendedEventsQueueCatchUpTriggerBudgetExceeded = "cratis.chronicle.appended_events_queue.catch_up_trigger_budget_exceeded";

    /// <summary>Unit of <see cref="AppendedEventsQueueCatchUpTriggerBudgetExceeded"/>.</summary>
    public const string AppendedEventsQueueCatchUpTriggerBudgetExceededUnit = "{trigger}";

    /// <summary>Number of events suspected undelivered.</summary>
    public const string AppendedEventsQueueSuspectedUndeliveredEvents = "cratis.chronicle.appended_events_queue.suspected_undelivered_events";

    /// <summary>Unit of <see cref="AppendedEventsQueueSuspectedUndeliveredEvents"/>.</summary>
    public const string AppendedEventsQueueSuspectedUndeliveredEventsUnit = "{event}";

    /// <summary>Number of observers spilled to catch-up.</summary>
    public const string AppendedEventsQueueObserverSpills = "cratis.chronicle.appended_events_queue.observer_spills";

    /// <summary>Unit of <see cref="AppendedEventsQueueObserverSpills"/>.</summary>
    public const string AppendedEventsQueueObserverSpillsUnit = "{spill}";

    /// <summary>Number of durable subscriptions that disagreed with the live subscriptions of an appended events queue.</summary>
    public const string AppendedEventsQueueDurableSubscriptionDisagreements = "cratis.chronicle.appended_events_queue.durable_subscription_disagreements";

    /// <summary>Unit of <see cref="AppendedEventsQueueDurableSubscriptionDisagreements"/>.</summary>
    public const string AppendedEventsQueueDurableSubscriptionDisagreementsUnit = "{subscription}";

    /// <summary>Number of observers the silo-local routing table and the subscriptions of an appended events queue disagreed on for a dispatched batch.</summary>
    public const string AppendedEventsQueueShadowRoutingDisagreements = "cratis.chronicle.appended_events_queue.shadow_routing_disagreements";

    /// <summary>Unit of <see cref="AppendedEventsQueueShadowRoutingDisagreements"/>.</summary>
    public const string AppendedEventsQueueShadowRoutingDisagreementsUnit = "{observer}";

    /// <summary>Number of observers held as dormant by the appended events queues of a silo: subscribed, with no activation.</summary>
    public const string ObserverDormant = "cratis.chronicle.observer.dormant";

    /// <summary>Unit of <see cref="ObserverDormant"/>.</summary>
    public const string ObserverDormantUnit = "{observer}";

    /// <summary>Number of observers released while dormant.</summary>
    public const string ObserverDormantReleases = "cratis.chronicle.observer.dormant_releases";

    /// <summary>Unit of <see cref="ObserverDormantReleases"/>.</summary>
    public const string ObserverDormantReleasesUnit = "{observer}";

    /// <summary>Number of dormant observers woken, by what woke them.</summary>
    public const string ObserverDormantWakes = "cratis.chronicle.observer.dormant_wakes";

    /// <summary>Unit of <see cref="ObserverDormantWakes"/>.</summary>
    public const string ObserverDormantWakesUnit = "{wake}";

    /// <summary>Number of dormant observer wakes that had to wait for a place under the wake admission of the silo.</summary>
    public const string ObserverDormantWakesDelayed = "cratis.chronicle.observer.dormant_wakes_delayed";

    /// <summary>Unit of <see cref="ObserverDormantWakesDelayed"/>.</summary>
    public const string ObserverDormantWakesDelayedUnit = "{wake}";

    /// <summary>Number of dormant observers the safety net looked at, by what it found: up to date, behind, not comparable, or due for the unconditional wake.</summary>
    public const string ObserverDormantSafetyNetChecks = "cratis.chronicle.observer.dormant_safety_net_checks";

    /// <summary>Unit of <see cref="ObserverDormantSafetyNetChecks"/>.</summary>
    public const string ObserverDormantSafetyNetChecksUnit = "{check}";

    /// <summary>Number of reports of observers whose stored cursor has stopped advancing with events waiting.</summary>
    public const string ObserverStuckBehind = "cratis.chronicle.observer.stuck_behind";

    /// <summary>Unit of <see cref="ObserverStuckBehind"/>.</summary>
    public const string ObserverStuckBehindUnit = "{observer}";

    /// <summary>Number of woken observers that resumed from their cursor or fell back to catch-up, by outcome.</summary>
    public const string ObserverDormantResumes = "cratis.chronicle.observer.dormant_resumes";

    /// <summary>Unit of <see cref="ObserverDormantResumes"/>.</summary>
    public const string ObserverDormantResumesUnit = "{resume}";

    /// <summary>Number of failed alert transitions.</summary>
    public const string AlertFailedTransitions = "cratis.chronicle.alert.failed_transitions";

    /// <summary>Unit of <see cref="AlertFailedTransitions"/>.</summary>
    public const string AlertFailedTransitionsUnit = "{transition}";

    /// <summary>Number of open alert incidents.</summary>
    public const string AlertOpenIncidents = "cratis.chronicle.alert.open_incidents";

    /// <summary>Unit of <see cref="AlertOpenIncidents"/>.</summary>
    public const string AlertOpenIncidentsUnit = "{incident}";

    /// <summary>Whether the open incident count is available.</summary>
    public const string AlertOpenIncidentsAvailable = "cratis.chronicle.alert.open_incidents_available";

    /// <summary>Unit of <see cref="AlertOpenIncidentsAvailable"/>.</summary>
    public const string AlertOpenIncidentsAvailableUnit = "1";

    /// <summary>Number of late results for abandoned deliveries.</summary>
    public const string AbandonedDeliveryLateResults = "cratis.chronicle.abandoned_delivery.late_results";

    /// <summary>Unit of <see cref="AbandonedDeliveryLateResults"/>.</summary>
    public const string AbandonedDeliveryLateResultsUnit = "{result}";

    /// <summary>Number of abandoned delivery hold expirations.</summary>
    public const string AbandonedDeliveryHoldExpirations = "cratis.chronicle.abandoned_delivery.hold_expirations";

    /// <summary>Unit of <see cref="AbandonedDeliveryHoldExpirations"/>.</summary>
    public const string AbandonedDeliveryHoldExpirationsUnit = "{delivery}";

    /// <summary>Time spent fencing abandoned deliveries.</summary>
    public const string AbandonedDeliveryFenceDuration = "cratis.chronicle.abandoned_delivery.fence_duration";

    /// <summary>Unit of <see cref="AbandonedDeliveryFenceDuration"/>.</summary>
    public const string AbandonedDeliveryFenceDurationUnit = "s";

    /// <summary>Number of connected clients.</summary>
    public const string ConnectedClientCount = "cratis.chronicle.connected_client.count";

    /// <summary>Unit of <see cref="ConnectedClientCount"/>.</summary>
    public const string ConnectedClientCountUnit = "{client}";

    /// <summary>Time spent waiting for a database schema lock.</summary>
    public const string SqlSchemaLockWaitDuration = "cratis.chronicle.sql.schema_lock.wait_duration";

    /// <summary>Unit of <see cref="SqlSchemaLockWaitDuration"/>.</summary>
    public const string SqlSchemaLockWaitDurationUnit = "s";

    /// <summary>Number of failed SQL live-query polls.</summary>
    public const string SqlLiveQueryPollFailures = "cratis.chronicle.sql.live_query.poll_failures";

    /// <summary>Unit of <see cref="SqlLiveQueryPollFailures"/>.</summary>
    public const string SqlLiveQueryPollFailuresUnit = "{poll}";

    /// <summary>Number of concurrent SQL insert collisions recovered.</summary>
    public const string SqlUpsertRecoveredCollisions = "cratis.chronicle.sql.upsert.recovered_collisions";

    /// <summary>Unit of <see cref="SqlUpsertRecoveredCollisions"/>.</summary>
    public const string SqlUpsertRecoveredCollisionsUnit = "{collision}";

    /// <summary>Number of encryption key operations refused because their identifier is under review.</summary>
    public const string SqlEncryptionKeyIdentifiersRefused = "cratis.chronicle.sql.encryption_key.refused_identifiers";

    /// <summary>Unit of <see cref="SqlEncryptionKeyIdentifiersRefused"/>.</summary>
    public const string SqlEncryptionKeyIdentifiersRefusedUnit = "{operation}";

    /// <summary>Number of failed composite key stamps.</summary>
    public const string SqlCompositeKeyStampFailures = "cratis.chronicle.sql.composite_key.stamp_failures";

    /// <summary>Unit of <see cref="SqlCompositeKeyStampFailures"/>.</summary>
    public const string SqlCompositeKeyStampFailuresUnit = "{failure}";

    /// <summary>Number of composite key collisions.</summary>
    public const string SqlCompositeKeyCollisions = "cratis.chronicle.sql.composite_key.collisions";

    /// <summary>Unit of <see cref="SqlCompositeKeyCollisions"/>.</summary>
    public const string SqlCompositeKeyCollisionsUnit = "{collision}";

    /// <summary>Current number of failed partitions of a resident observer, quarantined ones included.</summary>
    public const string ObserverFailedPartitions = "cratis.chronicle.observer.failed_partitions";

    /// <summary>Unit of <see cref="ObserverFailedPartitions"/>.</summary>
    public const string ObserverFailedPartitionsUnit = "{partition}";

    /// <summary>Current number of quarantined partitions of a resident observer.</summary>
    public const string ObserverQuarantinedPartitions = "cratis.chronicle.observer.quarantined_partitions";

    /// <summary>Unit of <see cref="ObserverQuarantinedPartitions"/>.</summary>
    public const string ObserverQuarantinedPartitionsUnit = "{partition}";

    /// <summary>1 while a resident observer is in the running state named by its state attribute, for states needing attention.</summary>
    public const string ObserverRunningState = "cratis.chronicle.observer.running_state";

    /// <summary>Unit of <see cref="ObserverRunningState"/>.</summary>
    public const string ObserverRunningStateUnit = "1";

    /// <summary>Number of observers resident in this process.</summary>
    public const string ObserverResident = "cratis.chronicle.observer.resident";

    /// <summary>Unit of <see cref="ObserverResident"/>.</summary>
    public const string ObserverResidentUnit = "{observer}";

    /// <summary>Event sequence slots between a resident observer's cursor and the end of the event sequence, as last sampled by the watchdog.</summary>
    public const string ObserverLagDistance = "cratis.chronicle.observer.lag_distance";

    /// <summary>Unit of <see cref="ObserverLagDistance"/>. The annotation is `{event}` but the count is event sequence slots, which include events of types the observer does not handle.</summary>
    public const string ObserverLagDistanceUnit = "{event}";

    /// <summary>1 while the watchdog's current sample says a resident observer is stalled, 0 while it says it is not.</summary>
    public const string ObserverStalled = "cratis.chronicle.observer.stalled";

    /// <summary>Unit of <see cref="ObserverStalled"/>.</summary>
    public const string ObserverStalledUnit = "1";

    /// <summary>Number of observer jobs running in this process.</summary>
    public const string JobRunning = "cratis.chronicle.job.running";

    /// <summary>Unit of <see cref="JobRunning"/>.</summary>
    public const string JobRunningUnit = "{job}";

    /// <summary>Number of handled steps of the running observer jobs of an observer.</summary>
    public const string ObserverJobHandledSteps = "cratis.chronicle.observer.job.handled_steps";

    /// <summary>Unit of <see cref="ObserverJobHandledSteps"/>.</summary>
    public const string ObserverJobHandledStepsUnit = "{step}";

    /// <summary>Number of steps of the running observer jobs of an observer.</summary>
    public const string ObserverJobTotalSteps = "cratis.chronicle.observer.job.total_steps";

    /// <summary>Unit of <see cref="ObserverJobTotalSteps"/>.</summary>
    public const string ObserverJobTotalStepsUnit = "{step}";

    /// <summary>Time the kernel waits for an observer subscriber call after dispatch.</summary>
    public const string ObserverSubscriberCallDuration = "cratis.chronicle.observer.subscriber_call.duration";

    /// <summary>Unit of <see cref="ObserverSubscriberCallDuration"/>.</summary>
    public const string ObserverSubscriberCallDurationUnit = "s";

    /// <summary>Number of calls to grains running on this silo, interleaved or not.</summary>
    public const string GrainCallsRunning = "cratis.chronicle.grain.calls.running";

    /// <summary>Unit of <see cref="GrainCallsRunning"/>.</summary>
    public const string GrainCallsRunningUnit = "{call}";

    /// <summary>Number of calls this silo has made to grains that have not been answered: running or queued at the grain.</summary>
    public const string GrainCallsPending = "cratis.chronicle.grain.calls.pending";

    /// <summary>Unit of <see cref="GrainCallsPending"/>.</summary>
    public const string GrainCallsPendingUnit = "{call}";

    /// <summary>Number of unanswered grain calls by grain type, event store, method and caller.</summary>
    public const string GrainCallsPendingByOperation = "cratis.chronicle.grain.calls.pending_by_operation";

    /// <summary>Unit of <see cref="GrainCallsPendingByOperation"/>.</summary>
    public const string GrainCallsPendingByOperationUnit = "{call}";

    /// <summary>How long the oldest unanswered call this silo made to a grain has been waiting.</summary>
    public const string GrainCallsOldestPendingAge = "cratis.chronicle.grain.calls.oldest_pending_age";

    /// <summary>Unit of <see cref="GrainCallsOldestPendingAge"/>.</summary>
    public const string GrainCallsOldestPendingAgeUnit = "s";

    /// <summary>The load status of this silo: 0 accepting, 1 degraded, 2 recovering.</summary>
    public const string KernelLoadStatus = "cratis.chronicle.kernel.load_status";

    /// <summary>Unit of <see cref="KernelLoadStatus"/>.</summary>
    public const string KernelLoadStatusUnit = "1";

    /// <summary>Number of gRPC streaming calls this silo is serving.</summary>
    public const string GrpcStreamsOpen = "cratis.chronicle.grpc.streams.open";

    /// <summary>Unit of <see cref="GrpcStreamsOpen"/>.</summary>
    public const string GrpcStreamsOpenUnit = "{stream}";

    /// <summary>Number of accepted registrations that have not been applied yet.</summary>
    public const string RegistrationPending = "cratis.chronicle.registration.pending";

    /// <summary>Unit of <see cref="RegistrationPending"/>.</summary>
    public const string RegistrationPendingUnit = "{registration}";

    /// <summary>How long the oldest accepted registration that has not been applied has been waiting.</summary>
    public const string RegistrationOldestPendingAge = "cratis.chronicle.registration.oldest_pending_age";

    /// <summary>Unit of <see cref="RegistrationOldestPendingAge"/>.</summary>
    public const string RegistrationOldestPendingAgeUnit = "s";

    /// <summary>The cratis.chronicle.registration.received metric.</summary>
    public const string RegistrationReceived = "cratis.chronicle.registration.received";

    /// <summary>Unit of <see cref="RegistrationReceived"/>.</summary>
    public const string RegistrationReceivedUnit = "{registration}";

    /// <summary>The cratis.chronicle.registration.definitions_received metric.</summary>
    public const string RegistrationDefinitionsReceived = "cratis.chronicle.registration.definitions_received";

    /// <summary>Unit of <see cref="RegistrationDefinitionsReceived"/>.</summary>
    public const string RegistrationDefinitionsReceivedUnit = "{definition}";

    /// <summary>The cratis.chronicle.registration.outcomes metric.</summary>
    public const string RegistrationOutcomes = "cratis.chronicle.registration.outcomes";

    /// <summary>Unit of <see cref="RegistrationOutcomes"/>.</summary>
    public const string RegistrationOutcomesUnit = "{registration}";

    /// <summary>The cratis.chronicle.registration.deferred_completions metric.</summary>
    public const string RegistrationDeferredCompletions = "cratis.chronicle.registration.deferred_completions";

    /// <summary>Unit of <see cref="RegistrationDeferredCompletions"/>.</summary>
    public const string RegistrationDeferredCompletionsUnit = "{registration}";

    /// <summary>The cratis.chronicle.registration.duration metric.</summary>
    public const string RegistrationDuration = "cratis.chronicle.registration.duration";

    /// <summary>Unit of <see cref="RegistrationDuration"/>.</summary>
    public const string RegistrationDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.detecting.duration metric.</summary>
    public const string RegistrationDetectingDuration = "cratis.chronicle.registration.detecting.duration";

    /// <summary>Unit of <see cref="RegistrationDetectingDuration"/>.</summary>
    public const string RegistrationDetectingDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.engine.duration metric.</summary>
    public const string RegistrationEngineDuration = "cratis.chronicle.registration.engine.duration";

    /// <summary>Unit of <see cref="RegistrationEngineDuration"/>.</summary>
    public const string RegistrationEngineDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.subscribing.duration metric.</summary>
    public const string RegistrationSubscribingDuration = "cratis.chronicle.registration.subscribing.duration";

    /// <summary>Unit of <see cref="RegistrationSubscribingDuration"/>.</summary>
    public const string RegistrationSubscribingDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.retiring.duration metric.</summary>
    public const string RegistrationRetiringDuration = "cratis.chronicle.registration.retiring.duration";

    /// <summary>Unit of <see cref="RegistrationRetiringDuration"/>.</summary>
    public const string RegistrationRetiringDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.validating.duration metric.</summary>
    public const string RegistrationValidatingDuration = "cratis.chronicle.registration.validating.duration";

    /// <summary>Unit of <see cref="RegistrationValidatingDuration"/>.</summary>
    public const string RegistrationValidatingDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.applying.duration metric.</summary>
    public const string RegistrationApplyingDuration = "cratis.chronicle.registration.applying.duration";

    /// <summary>Unit of <see cref="RegistrationApplyingDuration"/>.</summary>
    public const string RegistrationApplyingDurationUnit = "s";

    /// <summary>The cratis.chronicle.registration.admitting.duration metric.</summary>
    public const string RegistrationAdmittingDuration = "cratis.chronicle.registration.admitting.duration";

    /// <summary>Unit of <see cref="RegistrationAdmittingDuration"/>.</summary>
    public const string RegistrationAdmittingDurationUnit = "s";

    /// <summary>Number of jobs that ended with failures, or could not prepare their steps.</summary>
    public const string JobFailed = "cratis.chronicle.job.failed";

    /// <summary>Unit of <see cref="JobFailed"/>.</summary>
    public const string JobFailedUnit = "{job}";

    /// <summary>Duration of an append to an event sequence.</summary>
    public const string EventSequenceAppendDuration = "cratis.chronicle.event_sequence.append.duration";

    /// <summary>Unit of <see cref="EventSequenceAppendDuration"/>.</summary>
    public const string EventSequenceAppendDurationUnit = "s";

    /// <summary>Number of events handed out in a storage read batch.</summary>
    public const string StorageEventReadBatchEvents = "cratis.chronicle.storage.event_read.batch.events";

    /// <summary>Unit of <see cref="StorageEventReadBatchEvents"/>.</summary>
    public const string StorageEventReadBatchEventsUnit = "{event}";

    /// <summary>Number of unpaged event replies exceeding a large-read warning threshold.</summary>
    public const string EventSequenceLargeReads = "cratis.chronicle.event_sequence.read.large";

    /// <summary>Unit of <see cref="EventSequenceLargeReads"/>.</summary>
    public const string EventSequenceLargeReadsUnit = "{read}";

    /// <summary>Duration of a completed startup phase.</summary>
    public const string StartupPhaseDuration = "cratis.chronicle.startup.phase.duration";

    /// <summary>Unit of <see cref="StartupPhaseDuration"/>.</summary>
    public const string StartupPhaseDurationUnit = "s";

    /// <summary>Total duration of the startup task.</summary>
    public const string StartupDuration = "cratis.chronicle.startup.duration";

    /// <summary>Unit of <see cref="StartupDuration"/>.</summary>
    public const string StartupDurationUnit = "s";

    /// <summary>Whether the startup task has completed.</summary>
    public const string StartupCompleted = "cratis.chronicle.startup.completed";

    /// <summary>Unit of <see cref="StartupCompleted"/>.</summary>
    public const string StartupCompletedUnit = "1";

    /// <summary>Duration of background startup work.</summary>
    public const string StartupBackgroundDuration = "cratis.chronicle.startup.background.duration";

    /// <summary>Unit of <see cref="StartupBackgroundDuration"/>.</summary>
    public const string StartupBackgroundDurationUnit = "s";

    /// <summary>Number of completed or failed background startup units.</summary>
    public const string StartupBackgroundUnits = "cratis.chronicle.startup.background.units";

    /// <summary>Unit of <see cref="StartupBackgroundUnits"/>.</summary>
    public const string StartupBackgroundUnitsUnit = "{unit}";

    /// <summary>Version and commit of the running kernel.</summary>
    public const string BuildInfo = "cratis.chronicle.build.info";

    /// <summary>Unit of <see cref="BuildInfo"/>.</summary>
    public const string BuildInfoUnit = "1";

    /// <summary>Number of distinct schema texts cached by the appended event codec on this silo.</summary>
    public const string SerializationAppendedEventSchemas = "cratis.chronicle.serialization.appended_event_schemas";

    /// <summary>Unit of <see cref="SerializationAppendedEventSchemas"/>.</summary>
    public const string SerializationAppendedEventSchemasUnit = "{schema}";

    /// <summary>Seconds until the served TLS certificate expires; negative once expired.</summary>
    public const string TlsCertificateExpiry = "cratis.chronicle.tls.certificate.expiry";

    /// <summary>Unit of <see cref="TlsCertificateExpiry"/>.</summary>
    public const string TlsCertificateExpiryUnit = "s";

    /// <summary>Number of failed TLS certificate reloads.</summary>
    public const string TlsCertificateReloadFailures = "cratis.chronicle.tls.certificate.reload.failures";

    /// <summary>Unit of <see cref="TlsCertificateReloadFailures"/>.</summary>
    public const string TlsCertificateReloadFailuresUnit = "{reload}";
}
