// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry;

/// <summary>
/// The legacy telemetry metadata published by default until the next major release.
/// All of this is removed in the next major version.
/// </summary>
internal static class LegacyTelemetryNames
{
    /// <summary>
    /// The name of the legacy retry attempt metric. It repeated the partition failure metric and is not part of the convention names.
    /// </summary>
    internal const string PartitionRetryAttempts = "chronicle-observer-partition-retry-attempts";

    /// <summary>
    /// The description of <see cref="PartitionRetryAttempts"/>.
    /// </summary>
    internal const string PartitionRetryAttemptsDescription = "Number of times a failed partition was evaluated for retry per observer. Incremented on every partition failure, whether or not a retry ends up being scheduled, so it does not count retries that actually ran";

    /// <summary>
    /// The name of the legacy open incidents gauge.
    /// </summary>
    internal const string OpenIncidents = "chronicle-alerts-open-incidents";

    /// <summary>
    /// The name of the legacy open incidents availability gauge.
    /// </summary>
    internal const string OpenIncidentsAvailable = "chronicle-alerts-open-incidents-available";

    /// <summary>
    /// Gets the legacy metrics keyed by the convention metric name. Observable gauges select their instruments directly.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, LegacyMetric[]> Metrics = new Dictionary<string, LegacyMetric[]>
    {
        [WellKnownMetricNames.ObserverSuccessfulObservations] = [new("chronicle-observer-successful-observations", null, "Number of successful observations per observer in a given event store and namespace")],
        [WellKnownMetricNames.ObserverPartitionFailures] = [new("chronicle-observer-partitions-failed", null, "Number of failed handling attempts for partitions per observer in a given event store and namespace. Every failure is counted, including failures of retries, so the same partition counts once per failed attempt")],
        [WellKnownMetricNames.ObserverFirstPositions] = [new("chronicle-observer-first-positions", null, "Number of client observers initially positioned on a sequence with existing events")],
        [WellKnownMetricNames.ObserverPartitionsQuarantined] = [new("chronicle-observer-partitions-quarantined", null, "Number of partitions per observer that ran out of retry attempts and were quarantined. Does not count the observer itself being quarantined, see chronicle-observer-quarantined")],
        [WellKnownMetricNames.ObserverPartitionQuarantinesCleared] = [new("chronicle-observer-partition-quarantines-cleared", null, "Number of times an operator cleared the quarantine of a partition per observer, which also resets the retry budget of the partition")],
        [WellKnownMetricNames.ObserverQuarantines] = [new("chronicle-observer-quarantined", null, "Number of times an observer was quarantined")],
        [WellKnownMetricNames.ObserverSuspectedSkippedEvents] = [new("chronicle-observer-events-suspected-skipped", null, "Number of live events an observer's position moved past without the observer seeing any delivery path cover them. A suspicion, not proof")],
        [WellKnownMetricNames.ObserverZeroWorkCatchUps] = [new("chronicle-observer-zero-work-catch-ups", null, "Number of catch-up jobs per observer that concluded without moving the observer forward: no events handled and nothing read past its position")],
        [WellKnownMetricNames.ObserverCatchUpDeferrals] = [new("chronicle-observer-catch-up-deferrals", null, "Number of catch-ups per observer that were deferred instead of starting a catch-up job, by reason: no connected client, or too many catch-up jobs running")],
        [WellKnownMetricNames.ObserverClaimDivergences] = [new("chronicle-observer-claim-divergences", null, "Shadow partition-claim divergences from replaying/catching-up sets")],
        [WellKnownMetricNames.ObserverStateWrites] = [new("chronicle-observer-state-writes", null, "Number of successful observer state snapshot saves")],
        [WellKnownMetricNames.ObserverStateDirectWrites] = [new("chronicle-observer-state-direct-writes", null, "Number of direct MongoDB updates to observer state that matched a document")],
        [WellKnownMetricNames.ObserverDormantReleases] = [new("chronicle-observer-dormant-releases", null, "Number of observers released while dormant")],
        [WellKnownMetricNames.ObserverDormantWakes] = [new("chronicle-observer-dormant-wakes", null, "Number of dormant observers woken, by what woke them")],
        [WellKnownMetricNames.ObserverDormantWakesDelayed] = [new("chronicle-observer-dormant-wakes-delayed", null, "Number of dormant observer wakes that waited for a place under the wake admission of the silo")],
        [WellKnownMetricNames.ObserverDormantSafetyNetChecks] = [new("chronicle-observer-dormant-safety-net-checks", null, "Number of dormant observers the safety net looked at, by what it found")],
        [WellKnownMetricNames.ObserverDormantResumes] = [new("chronicle-observer-dormant-resumes", null, "Number of woken observers that resumed from their cursor or fell back to catch-up, by outcome")],
        [WellKnownMetricNames.WebhookProbesScheduled] = [new("chronicle-webhook-probe-scheduled", null, null)],
        [WellKnownMetricNames.WebhookProbeAttempts] = [new("chronicle-webhook-probe-attempts", null, null)],
        [WellKnownMetricNames.WebhookProbeFailures] = [new("chronicle-webhook-probe-failures", null, null)],
        [WellKnownMetricNames.WebhookProbeSuccesses] = [new("chronicle-webhook-probe-successes", null, null)],
        [WellKnownMetricNames.WebhookProbeResumes] = [new("chronicle-webhook-probe-resumes", null, null)],
        [WellKnownMetricNames.WebhookProbesDeferred] = [new("chronicle-webhook-probe-deferred", null, null)],
        [WellKnownMetricNames.WebhookProbesSkipped] = [new("chronicle-webhook-probe-skipped", null, null)],
        [WellKnownMetricNames.WebhookProbesCancelled] = [new("chronicle-webhook-probe-cancelled", null, null)],
        [WellKnownMetricNames.WebhookCircuitOpenings] = [new("chronicle-webhook-circuit-opened", null, "Number of webhook circuit openings per target authority")],
        [WellKnownMetricNames.WebhookCircuitRejections] = [new("chronicle-webhook-circuit-rejected", null, "Number of webhook deliveries deferred because the target circuit is open")],
        [WellKnownMetricNames.EventSequenceAppendedEvents] = [new("chronicle-event-sequences-appended-events", null, "Number of events appended to the event sequence")],
        [WellKnownMetricNames.EventSequenceDuplicateSequenceNumbers] = [new("chronicle-event-sequences-duplicate-event-sequence-numbers", null, "Number of duplicate event sequence numbers")],
        [WellKnownMetricNames.EventSequenceNumberCollisionsExhausted] = [new("chronicle-event-sequences-sequence-number-collisions-exhausted", null, "Number of appends that reached the sequence number collision limit")],
        [WellKnownMetricNames.EventSequenceAppendFailures] = [new("chronicle-event-sequences-failed-appended-events", null, "Number of events that failed to be appended to the event sequence")],
        [WellKnownMetricNames.EventSequenceConstraintViolations] = [new("chronicle-event-sequences-constraint-violations", null, "Number of constraint violations")],
        [WellKnownMetricNames.EventSequenceUnknownAppendOutcomes] = [new("chronicle-event-sequences-append-outcomes-unknown", null, "Number of appends whose storage outcome could not be settled")],
        [WellKnownMetricNames.ConstraintIndexesRebuilding] = [new("chronicle-event-sequences-constraint-indexes-rebuilding", null, "Constraints whose index is held as rebuilding and refuses governed appends")],
        [WellKnownMetricNames.ConstraintIndexRebuildEnds] = [new("chronicle-event-sequences-constraint-index-rebuild-ends", null, "Ended constraint index rebuilds by handoff reason")],
        [WellKnownMetricNames.ConstraintIndexUpdateFailures] = [new("chronicle-event-sequences-constraint-index-update-failures", null, "Number of failed constraint index attempts")],
        [WellKnownMetricNames.ConstraintIndexSettledErrors] = [new("chronicle-event-sequences-constraint-index-settled-errors", null, "Number of constraint index events settled with a deterministic error")],
        [WellKnownMetricNames.ConstraintIndexPoisonEvents] = [new("chronicle-event-sequences-constraint-index-poison-events", null, "Number of constraint event effects settled after five identical non-transient failures")],
        [WellKnownMetricNames.ConstraintIndexRepairs] = [new("chronicle-event-sequences-constraint-index-repairs", null, "Number of completed constraint index repairs")],
        [WellKnownMetricNames.ConstraintIndexRefusals] = [new("chronicle-event-sequences-constraint-index-refusals", null, "Number of appends refused for pending constraint indexes")],
        [WellKnownMetricNames.ConstraintIndexLag] = [new("chronicle-event-sequences-constraint-index-lag", null, "Events not yet covered by confirmed constraint updates")],
        [WellKnownMetricNames.AppendedEventsQueueEnqueuedEvents] = [new("chronicle-appended-events-queue-events-enqueued", null, "Number of events enqueued")],
        [WellKnownMetricNames.AppendedEventsQueueHandledEvents] = [new("chronicle-appended-events-queue-events-handled", null, "Number of events processed")],
        [WellKnownMetricNames.AppendedEventsQueueHandlingFailures] = [new("chronicle-appended-events-queue-events-handling-failures", null, "Number of events that has handling failures")],
        [WellKnownMetricNames.AppendedEventsQueueSpilledEvents] = [new("chronicle-appended-events-queue-events-spilled-to-catchup", null, "Number of events spilled to observer catch-up when the queue was full")],
        [WellKnownMetricNames.AppendedEventsQueueCatchUpTriggerBudgetExceeded] = [new("chronicle-appended-events-queue-catchup-trigger-budget-exceeded", null, "Number of spilled observer catch-up triggers still failing after the warning budget")],
        [WellKnownMetricNames.AppendedEventsQueueSuspectedUndeliveredEvents] = [new("chronicle-appended-events-queue-suspected-undelivered-events", null, "Number of event deliveries to an observer whose dispatch failed; one event can count once per observer")],
        [WellKnownMetricNames.AppendedEventsQueueObserverSpills] = [new("chronicle-appended-events-queue-observers-spilled-to-catchup", null, "Number of times an observer was moved from live delivery to catch-up, by reason")],
        [WellKnownMetricNames.AppendedEventsQueueDurableSubscriptionDisagreements] = [new("chronicle-appended-events-queue-durable-subscription-disagreements", null, "Number of durable subscriptions that disagreed with the live subscriptions of the queue, by kind of disagreement")],
        [WellKnownMetricNames.AppendedEventsQueueShadowRoutingDisagreements] = [new("chronicle-appended-events-queue-shadow-routing-disagreements", null, "Number of observers the silo-local routing table and the subscriptions of the queue disagreed on for a dispatched batch, by kind of disagreement")],
        [WellKnownMetricNames.AlertFailedTransitions] = [new("chronicle-alert-transitions-failed", null, "Number of failed attempts to record observer alert transitions")],
        [WellKnownMetricNames.AbandonedDeliveryLateResults] = [new("abandoned-delivery-late-results", null, "Client results received after the delivery deadline")],
        [WellKnownMetricNames.AbandonedDeliveryHoldExpirations] = [new("abandoned-delivery-hold-expirations", null, "Client deliveries released by the maximum hold")],
        [WellKnownMetricNames.AbandonedDeliveryFenceDuration] = [new("abandoned-delivery-fence-duration", "s", "Time an abandoned client delivery remained held")],
        [WellKnownMetricNames.ConnectedClientCount] = [new("chronicle-connected-clients", null, "Number of connected clients")],
        [WellKnownMetricNames.SqlSchemaLockWaitDuration] = [new("chronicle-sql-schema-lock-wait", "s", "Time spent waiting for a database schema lock")],
        [WellKnownMetricNames.SqlLiveQueryPollFailures] = [new("chronicle-sql-live-query-poll-failures", null, "Failed SQL live-query polls; each is retried")],
        [WellKnownMetricNames.SqlUpsertRecoveredCollisions] = [new("chronicle-sql-upsert-collisions-recovered", null, "Concurrent SQL insert collisions recovered by storage")],
        [WellKnownMetricNames.SqlEncryptionKeyIdentifiersRefused] = [new("chronicle-sql-encryption-key-identifiers-refused", null, "Encryption key operations refused because their identifier is under review")],
        [WellKnownMetricNames.SqlCompositeKeyStampFailures] = [new("chronicle.sql.composite_key.stamp_failures", null, null)],
        [WellKnownMetricNames.SqlCompositeKeyCollisions] = [new("chronicle.sql.composite_key.collisions", null, null)],
    };

    /// <summary>
    /// Gets the observable metrics whose selected instruments are created directly by their snapshot publisher.
    /// </summary>
    internal static readonly IReadOnlySet<string> ObservableMetrics = new HashSet<string>
    {
        WellKnownMetricNames.AlertOpenIncidents,
        WellKnownMetricNames.AlertOpenIncidentsAvailable
    };

    /// <summary>
    /// Gets the metrics introduced after the shared convention. They have no legacy name, so they are published under
    /// their convention name and attribute keys in every naming mode.
    /// </summary>
    internal static readonly IReadOnlySet<string> ConventionOnlyMetrics = new HashSet<string>
    {
        WellKnownMetricNames.ObserverFailedPartitions,
        WellKnownMetricNames.ObserverQuarantinedPartitions,
        WellKnownMetricNames.ObserverRunningState,
        WellKnownMetricNames.ObserverResident,
        WellKnownMetricNames.ObserverLagDistance,
        WellKnownMetricNames.ObserverStalled,
        WellKnownMetricNames.ObserverStuckBehind,
        WellKnownMetricNames.ObserverDormant,
        WellKnownMetricNames.JobRunning,
        WellKnownMetricNames.GrainCallsRunning,
        WellKnownMetricNames.GrainCallsPending,
        WellKnownMetricNames.GrainCallsPendingByOperation,
        WellKnownMetricNames.GrainCallsOldestPendingAge,
        WellKnownMetricNames.KernelLoadStatus,
        WellKnownMetricNames.GrpcStreamsOpen,
        WellKnownMetricNames.RegistrationPending,
        WellKnownMetricNames.RegistrationOldestPendingAge,
        WellKnownMetricNames.RegistrationReceived,
        WellKnownMetricNames.RegistrationDefinitionsReceived,
        WellKnownMetricNames.RegistrationOutcomes,
        WellKnownMetricNames.RegistrationDeferredCompletions,
        WellKnownMetricNames.RegistrationDuration,
        WellKnownMetricNames.RegistrationDetectingDuration,
        WellKnownMetricNames.RegistrationEngineDuration,
        WellKnownMetricNames.RegistrationSubscribingDuration,
        WellKnownMetricNames.RegistrationRetiringDuration,
        WellKnownMetricNames.RegistrationValidatingDuration,
        WellKnownMetricNames.RegistrationApplyingDuration,
        WellKnownMetricNames.RegistrationAdmittingDuration,
        WellKnownMetricNames.JobFailed,
        WellKnownMetricNames.ObserverJobHandledSteps,
        WellKnownMetricNames.ObserverJobTotalSteps,
        WellKnownMetricNames.ObserverSubscriberCallDuration,
        WellKnownMetricNames.EventSequenceAppendDuration,
        WellKnownMetricNames.StorageEventReadBatchEvents,
        WellKnownMetricNames.EventSequenceLargeReads,
        WellKnownMetricNames.ProjectionCachedGraphs,
        WellKnownMetricNames.ProjectionPipelines,
        WellKnownMetricNames.ProjectionFuturesStored,
        WellKnownMetricNames.ProjectionFuturesResolved,
        WellKnownMetricNames.ProjectionFuturesStorageRetries,
        WellKnownMetricNames.ProjectionFuturesListReads,
        WellKnownMetricNames.ProjectionFuturesEntriesReturned,
        WellKnownMetricNames.ProjectionFuturesPending,
        WellKnownMetricNames.ProjectionFuturesOldestPendingAge,
        WellKnownMetricNames.ProjectionFuturesRejectedCreationCandidates,
        WellKnownMetricNames.StartupPhaseDuration,
        WellKnownMetricNames.StartupDuration,
        WellKnownMetricNames.StartupCompleted,
        WellKnownMetricNames.StartupBackgroundDuration,
        WellKnownMetricNames.StartupBackgroundUnits,
        WellKnownMetricNames.BuildInfo,
        WellKnownMetricNames.SerializationAppendedEventSchemas,
        WellKnownMetricNames.TlsCertificateExpiry,
        WellKnownMetricNames.TlsCertificateReloadFailures
    };

    /// <summary>
    /// Gets the legacy metric attribute keys keyed by the registry attribute key.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> MetricAttributeKeys = new Dictionary<string, string>
    {
        [WellKnownTelemetryAttributes.EventStoreName] = "EventStore",
        [WellKnownTelemetryAttributes.EventStoreNamespace] = "Namespace",
        [WellKnownTelemetryAttributes.ObserverId] = "ObserverId",
        [WellKnownTelemetryAttributes.EventSequenceId] = "EventSequenceId",
        [WellKnownTelemetryAttributes.EventTypeId] = "eventName",
        [WellKnownTelemetryAttributes.AppendedEventsQueueId] = "QueueId",
        [WellKnownTelemetryAttributes.ObserverSpillReason] = "Reason",
        [WellKnownTelemetryAttributes.DurableSubscriptionDisagreement] = "Disagreement",
        [WellKnownTelemetryAttributes.ShadowRoutingDisagreement] = "ShadowRoutingDisagreement",
        [WellKnownTelemetryAttributes.AlertCondition] = "Condition",
        [WellKnownTelemetryAttributes.AlertSeverity] = "Severity",
        [WellKnownTelemetryAttributes.AbandonedDeliveryResultState] = "state",
        [WellKnownTelemetryAttributes.ObserverClaimDivergence] = "divergence",
        [WellKnownTelemetryAttributes.ObserverWakeCause] = "WakeCause",
        [WellKnownTelemetryAttributes.ObserverResumeOutcome] = "ResumeOutcome",
        [WellKnownTelemetryAttributes.ObserverCatchUpDeferralReason] = "CatchUpDeferralReason",
        [WellKnownTelemetryAttributes.ObserverStateWriteCause] = "StateWriteCause",
        [WellKnownTelemetryAttributes.ObserverStateWriteKind] = "StateWriteKind",
        [WellKnownTelemetryAttributes.ObserverSafetyNetOutcome] = "SafetyNetOutcome",
        [WellKnownTelemetryAttributes.WebhookAuthority] = "authority",
        [WellKnownTelemetryAttributes.SqlProvider] = "provider",
        [WellKnownTelemetryAttributes.SqlSchemaLockOutcome] = "outcome",
        [WellKnownTelemetryAttributes.SqlLiveQueryName] = "query",
        [WellKnownTelemetryAttributes.SqlLiveQueryFailureKind] = "kind",
        [WellKnownTelemetryAttributes.SqlUpsertOperation] = "operation",
    };

    /// <summary>
    /// Gets the metric attribute keys added after the shared convention. Legacy series keep their original dimensions,
    /// so these keys are left out of them and recorded on the convention series only.
    /// </summary>
    internal static readonly IReadOnlySet<string> ConventionOnlyMetricAttributeKeys = new HashSet<string>
    {
        WellKnownTelemetryAttributes.Replay,
        WellKnownTelemetryAttributes.ObserverSubscriberCallOutcome,
        WellKnownTelemetryAttributes.StorageReadOperation,
        WellKnownTelemetryAttributes.StorageKind,
        WellKnownTelemetryAttributes.EventSequenceReadOperation
    };

    /// <summary>
    /// Gets the legacy span attribute keys keyed by the registry attribute key.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> SpanAttributeKeys = new Dictionary<string, string>
    {
        [WellKnownTelemetryAttributes.EventSourceType] = "cratis.eventsource.type",
        [WellKnownTelemetryAttributes.EventSourceId] = "cratis.eventsource.id",
        [WellKnownTelemetryAttributes.EventStoreName] = "cratis.eventstore.name",
        [WellKnownTelemetryAttributes.EventStoreNamespace] = "cratis.eventstore.namespace",
        [WellKnownTelemetryAttributes.EventSequenceId] = "cratis.eventsequence.id",
        [WellKnownTelemetryAttributes.ConnectionId] = "cratis.connection.id",
        [WellKnownTelemetryAttributes.EventTypeId] = "cratis.eventtype.id",
    };

    /// <summary>
    /// Translates a registry metric attribute key to its legacy key.
    /// </summary>
    /// <param name="key">The registry key.</param>
    /// <returns>The legacy key, the key itself when it has no legacy key, or empty when legacy series leave it out.</returns>
    internal static string ToLegacyMetricKey(string key)
    {
        if (ConventionOnlyMetricAttributeKeys.Contains(key)) return string.Empty;
        return MetricAttributeKeys.TryGetValue(key, out var legacy) ? legacy : key;
    }
}
