// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Chronicle.Diagnostics.for_WellKnownTelemetryNames;

public partial class when_listing_all_names : given.all_telemetry_names
{
    static readonly Dictionary<string, string> _expected = new()
    {
        ["Attributes.CorrelationId"] = "cratis.correlation_id",
        ["Attributes.EventStoreName"] = "cratis.event_store.name",
        ["Attributes.EventStoreNamespace"] = "cratis.event_store.namespace",
        ["Attributes.TenantId"] = "cratis.tenant.id",
        ["Attributes.EventSequenceId"] = "cratis.event_sequence.id",
        ["Attributes.EventSequenceNumber"] = "cratis.event_sequence.number",
        ["Attributes.EventSequenceReadOperation"] = "cratis.chronicle.event_sequence.read.operation",
        ["Attributes.StorageKind"] = "cratis.chronicle.storage.kind",
        ["Attributes.StorageReadOperation"] = "cratis.chronicle.storage.read.operation",
        ["Attributes.EventTypeId"] = "cratis.event_type.id",
        ["Attributes.EventTypeGeneration"] = "cratis.event_type.generation",
        ["Attributes.EventSourceType"] = "cratis.event_source.type",
        ["Attributes.EventSourceId"] = "cratis.event_source.id",
        ["Attributes.EventCount"] = "cratis.event.count",
        ["Attributes.ObserverId"] = "cratis.observer.id",
        ["Attributes.ObserverType"] = "cratis.observer.type",
        ["Attributes.ObserverSubscriberCallOutcome"] = "cratis.chronicle.observer.subscriber_call.outcome",
        ["Attributes.RegistrationKind"] = "cratis.chronicle.registration.kind",
        ["Attributes.RegistrationOutcome"] = "cratis.chronicle.registration.outcome",
        ["Attributes.Replay"] = "cratis.replay",
        ["Attributes.RetryAttempt"] = "cratis.retry.attempt",
        ["Attributes.ConnectionId"] = "cratis.chronicle.connection.id",
        ["Attributes.AppendedEventsQueueId"] = "cratis.chronicle.appended_events_queue.id",
        ["Attributes.ObserverSpillReason"] = "cratis.chronicle.observer.spill_reason",
        ["Attributes.DurableSubscriptionDisagreement"] = "cratis.chronicle.observer.durable_subscription_disagreement",
        ["Attributes.ShadowRoutingDisagreement"] = "cratis.chronicle.observer.shadow_routing_disagreement",
        ["Attributes.ObserverClaimDivergence"] = "cratis.chronicle.observer.claim_divergence",
        ["Attributes.ObserverWakeCause"] = "cratis.chronicle.observer.wake_cause",
        ["Attributes.ObserverResumeOutcome"] = "cratis.chronicle.observer.resume_outcome",
        ["Attributes.ObserverCatchUpDeferralReason"] = "cratis.chronicle.observer.catch_up_deferral_reason",
        ["Attributes.ObserverStateWriteCause"] = "cratis.chronicle.observer.state_write_cause",
        ["Attributes.ObserverStateWriteKind"] = "cratis.chronicle.observer.state_write_kind",
        ["Attributes.ObserverSafetyNetOutcome"] = "cratis.chronicle.observer.safety_net_outcome",
        ["Attributes.AlertCondition"] = "cratis.chronicle.alert.condition",
        ["Attributes.AlertSeverity"] = "cratis.chronicle.alert.severity",
        ["Attributes.AbandonedDeliveryResultState"] = "cratis.chronicle.abandoned_delivery.result_state",
        ["Attributes.WebhookAuthority"] = "cratis.chronicle.webhook.authority",
        ["Attributes.SqlProvider"] = "cratis.chronicle.sql.provider",
        ["Attributes.SqlSchemaLockOutcome"] = "cratis.chronicle.sql.schema_lock.outcome",
        ["Attributes.SqlLiveQueryName"] = "cratis.chronicle.sql.live_query.name",
        ["Attributes.SqlLiveQueryFailureKind"] = "cratis.chronicle.sql.live_query.failure_kind",
        ["Attributes.SqlUpsertOperation"] = "cratis.chronicle.sql.upsert.operation",
        ["Attributes.ObserverState"] = "cratis.chronicle.observer.state",
        ["Attributes.JobType"] = "cratis.chronicle.job.type",
        ["Attributes.GrainType"] = "cratis.chronicle.grain.type",
        ["Attributes.GrainMethod"] = "cratis.chronicle.grain.method",
        ["Attributes.GrainCaller"] = "cratis.chronicle.grain.caller",
        ["Attributes.StartupPhase"] = "cratis.chronicle.startup.phase",
        ["Attributes.StartupBackgroundOutcome"] = "cratis.chronicle.startup.background.outcome",
        ["Attributes.BuildVersion"] = "cratis.chronicle.build.version",
        ["Attributes.BuildCommit"] = "cratis.chronicle.build.commit",
        ["Metrics.ObserverSuccessfulObservations"] = "cratis.chronicle.observer.successful_observations",
        ["Metrics.ObserverPartitionFailures"] = "cratis.chronicle.observer.partition_failures",
        ["Metrics.ObserverFirstPositions"] = "cratis.chronicle.observer.first_positions",
        ["Metrics.ObserverPartitionsQuarantined"] = "cratis.chronicle.observer.partitions_quarantined",
        ["Metrics.ObserverPartitionQuarantinesCleared"] = "cratis.chronicle.observer.partition_quarantines_cleared",
        ["Metrics.ObserverQuarantines"] = "cratis.chronicle.observer.quarantines",
        ["Metrics.ObserverSuspectedSkippedEvents"] = "cratis.chronicle.observer.suspected_skipped_events",
        ["Metrics.ObserverZeroWorkCatchUps"] = "cratis.chronicle.observer.zero_work_catch_ups",
        ["Metrics.ObserverCatchUpDeferrals"] = "cratis.chronicle.observer.catch_up_deferrals",
        ["Metrics.ObserverClaimDivergences"] = "cratis.chronicle.observer.claim_divergences",
        ["Metrics.ObserverStateWrites"] = "cratis.chronicle.observer.state_writes",
        ["Metrics.ObserverStateDirectWrites"] = "cratis.chronicle.observer.state_direct_writes",
        ["Metrics.WebhookProbesScheduled"] = "cratis.chronicle.webhook.probes_scheduled",
        ["Metrics.WebhookProbeAttempts"] = "cratis.chronicle.webhook.probe_attempts",
        ["Metrics.WebhookProbeFailures"] = "cratis.chronicle.webhook.probe_failures",
        ["Metrics.WebhookProbeSuccesses"] = "cratis.chronicle.webhook.probe_successes",
        ["Metrics.WebhookProbeResumes"] = "cratis.chronicle.webhook.probe_resumes",
        ["Metrics.WebhookProbesDeferred"] = "cratis.chronicle.webhook.probes_deferred",
        ["Metrics.WebhookProbesSkipped"] = "cratis.chronicle.webhook.probes_skipped",
        ["Metrics.WebhookProbesCancelled"] = "cratis.chronicle.webhook.probes_cancelled",
        ["Metrics.WebhookCircuitOpenings"] = "cratis.chronicle.webhook.circuit_openings",
        ["Metrics.WebhookCircuitRejections"] = "cratis.chronicle.webhook.circuit_rejections",
        ["Metrics.EventSequenceAppendedEvents"] = "cratis.chronicle.event_sequence.appended_events",
        ["Metrics.EventSequenceDuplicateSequenceNumbers"] = "cratis.chronicle.event_sequence.duplicate_sequence_numbers",
        ["Metrics.EventSequenceNumberCollisionsExhausted"] = "cratis.chronicle.event_sequence.sequence_number_collisions_exhausted",
        ["Metrics.EventSequenceAppendFailures"] = "cratis.chronicle.event_sequence.append_failures",
        ["Metrics.EventSequenceConstraintViolations"] = "cratis.chronicle.event_sequence.constraint_violations",
        ["Metrics.EventSequenceUnknownAppendOutcomes"] = "cratis.chronicle.event_sequence.unknown_append_outcomes",
        ["Metrics.ConstraintIndexesRebuilding"] = "cratis.chronicle.constraint_index.rebuilding",
        ["Metrics.ConstraintIndexRebuildEnds"] = "cratis.chronicle.constraint_index.rebuild_ends",
        ["Metrics.ConstraintIndexUpdateFailures"] = "cratis.chronicle.constraint_index.update_failures",
        ["Metrics.ConstraintIndexSettledErrors"] = "cratis.chronicle.constraint_index.settled_errors",
        ["Metrics.ConstraintIndexPoisonEvents"] = "cratis.chronicle.constraint_index.poison_events",
        ["Metrics.ConstraintIndexRepairs"] = "cratis.chronicle.constraint_index.repairs",
        ["Metrics.ConstraintIndexRefusals"] = "cratis.chronicle.constraint_index.refusals",
        ["Metrics.ConstraintIndexLag"] = "cratis.chronicle.constraint_index.lag",
        ["Metrics.AppendedEventsQueueEnqueuedEvents"] = "cratis.chronicle.appended_events_queue.enqueued_events",
        ["Metrics.AppendedEventsQueueHandledEvents"] = "cratis.chronicle.appended_events_queue.handled_events",
        ["Metrics.AppendedEventsQueueHandlingFailures"] = "cratis.chronicle.appended_events_queue.handling_failures",
        ["Metrics.AppendedEventsQueueSpilledEvents"] = "cratis.chronicle.appended_events_queue.spilled_events",
        ["Metrics.AppendedEventsQueueCatchUpTriggerBudgetExceeded"] = "cratis.chronicle.appended_events_queue.catch_up_trigger_budget_exceeded",
        ["Metrics.AppendedEventsQueueSuspectedUndeliveredEvents"] = "cratis.chronicle.appended_events_queue.suspected_undelivered_events",
        ["Metrics.AppendedEventsQueueObserverSpills"] = "cratis.chronicle.appended_events_queue.observer_spills",
        ["Metrics.AppendedEventsQueueDurableSubscriptionDisagreements"] = "cratis.chronicle.appended_events_queue.durable_subscription_disagreements",
        ["Metrics.AppendedEventsQueueShadowRoutingDisagreements"] = "cratis.chronicle.appended_events_queue.shadow_routing_disagreements",
        ["Metrics.AlertFailedTransitions"] = "cratis.chronicle.alert.failed_transitions",
        ["Metrics.AlertOpenIncidents"] = "cratis.chronicle.alert.open_incidents",
        ["Metrics.AlertOpenIncidentsAvailable"] = "cratis.chronicle.alert.open_incidents_available",
        ["Metrics.AbandonedDeliveryLateResults"] = "cratis.chronicle.abandoned_delivery.late_results",
        ["Metrics.AbandonedDeliveryHoldExpirations"] = "cratis.chronicle.abandoned_delivery.hold_expirations",
        ["Metrics.AbandonedDeliveryFenceDuration"] = "cratis.chronicle.abandoned_delivery.fence_duration",
        ["Metrics.ConnectedClientCount"] = "cratis.chronicle.connected_client.count",
        ["Metrics.ProjectionCachedGraphs"] = "cratis.chronicle.projection.cached_graphs",
        ["Metrics.ProjectionPipelines"] = "cratis.chronicle.projection.pipelines",
        ["Metrics.ProjectionFuturesStored"] = "cratis.chronicle.projection.futures.stored",
        ["Metrics.ProjectionFuturesResolved"] = "cratis.chronicle.projection.futures.resolved",
        ["Metrics.ProjectionFuturesStorageRetries"] = "cratis.chronicle.projection.futures.storage_retries",
        ["Metrics.ProjectionFuturesListReads"] = "cratis.chronicle.projection.futures.list_reads",
        ["Metrics.ProjectionFuturesEntriesReturned"] = "cratis.chronicle.projection.futures.entries_returned",
        ["Metrics.ProjectionFuturesPending"] = "cratis.chronicle.projection.futures.pending",
        ["Metrics.ProjectionFuturesOldestPendingAge"] = "cratis.chronicle.projection.futures.oldest_pending_age",
        ["Metrics.ProjectionFuturesRejectedCreationCandidates"] = "cratis.chronicle.projection.futures.rejected_creation_candidates",
        ["Metrics.StartupPhaseDuration"] = "cratis.chronicle.startup.phase.duration",
        ["Metrics.StartupDuration"] = "cratis.chronicle.startup.duration",
        ["Metrics.StartupCompleted"] = "cratis.chronicle.startup.completed",
        ["Metrics.StartupBackgroundDuration"] = "cratis.chronicle.startup.background.duration",
        ["Metrics.StartupBackgroundUnits"] = "cratis.chronicle.startup.background.units",
        ["Metrics.BuildInfo"] = "cratis.chronicle.build.info",
        ["Metrics.SerializationAppendedEventSchemas"] = "cratis.chronicle.serialization.appended_event_schemas",
        ["Metrics.TlsCertificateExpiry"] = "cratis.chronicle.tls.certificate.expiry",
        ["Metrics.TlsCertificateReloadFailures"] = "cratis.chronicle.tls.certificate.reload.failures",
        ["Metrics.SqlSchemaLockWaitDuration"] = "cratis.chronicle.sql.schema_lock.wait_duration",
        ["Metrics.SqlLiveQueryPollFailures"] = "cratis.chronicle.sql.live_query.poll_failures",
        ["Metrics.SqlUpsertRecoveredCollisions"] = "cratis.chronicle.sql.upsert.recovered_collisions",
        ["Metrics.SqlEncryptionKeyIdentifiersRefused"] = "cratis.chronicle.sql.encryption_key.refused_identifiers",
        ["Metrics.SqlCompositeKeyStampFailures"] = "cratis.chronicle.sql.composite_key.stamp_failures",
        ["Metrics.SqlCompositeKeyCollisions"] = "cratis.chronicle.sql.composite_key.collisions",
        ["Metrics.ObserverFailedPartitions"] = "cratis.chronicle.observer.failed_partitions",
        ["Metrics.ObserverQuarantinedPartitions"] = "cratis.chronicle.observer.quarantined_partitions",
        ["Metrics.ObserverRunningState"] = "cratis.chronicle.observer.running_state",
        ["Metrics.ObserverResident"] = "cratis.chronicle.observer.resident",
        ["Metrics.ObserverLagDistance"] = "cratis.chronicle.observer.lag_distance",
        ["Metrics.ObserverStalled"] = "cratis.chronicle.observer.stalled",
        ["Metrics.ObserverDormant"] = "cratis.chronicle.observer.dormant",
        ["Metrics.ObserverDormantReleases"] = "cratis.chronicle.observer.dormant_releases",
        ["Metrics.ObserverDormantWakes"] = "cratis.chronicle.observer.dormant_wakes",
        ["Metrics.ObserverDormantWakesDelayed"] = "cratis.chronicle.observer.dormant_wakes_delayed",
        ["Metrics.ObserverDormantResumes"] = "cratis.chronicle.observer.dormant_resumes",
        ["Metrics.ObserverDormantSafetyNetChecks"] = "cratis.chronicle.observer.dormant_safety_net_checks",
        ["Metrics.ObserverStuckBehind"] = "cratis.chronicle.observer.stuck_behind",
        ["Metrics.JobRunning"] = "cratis.chronicle.job.running",
        ["Metrics.GrainCallsRunning"] = "cratis.chronicle.grain.calls.running",
        ["Metrics.GrainCallsPending"] = "cratis.chronicle.grain.calls.pending",
        ["Metrics.GrainCallsPendingByOperation"] = "cratis.chronicle.grain.calls.pending_by_operation",
        ["Metrics.GrainCallsOldestPendingAge"] = "cratis.chronicle.grain.calls.oldest_pending_age",
        ["Metrics.KernelLoadStatus"] = "cratis.chronicle.kernel.load_status",
        ["Metrics.GrpcStreamsOpen"] = "cratis.chronicle.grpc.streams.open",
        ["Metrics.RegistrationPending"] = "cratis.chronicle.registration.pending",
        ["Metrics.RegistrationOldestPendingAge"] = "cratis.chronicle.registration.oldest_pending_age",
        ["Metrics.RegistrationReceived"] = "cratis.chronicle.registration.received",
        ["Metrics.RegistrationDefinitionsReceived"] = "cratis.chronicle.registration.definitions_received",
        ["Metrics.RegistrationOutcomes"] = "cratis.chronicle.registration.outcomes",
        ["Metrics.RegistrationDeferredCompletions"] = "cratis.chronicle.registration.deferred_completions",
        ["Metrics.RegistrationDuration"] = "cratis.chronicle.registration.duration",
        ["Metrics.RegistrationDetectingDuration"] = "cratis.chronicle.registration.detecting.duration",
        ["Metrics.RegistrationEngineDuration"] = "cratis.chronicle.registration.engine.duration",
        ["Metrics.RegistrationSubscribingDuration"] = "cratis.chronicle.registration.subscribing.duration",
        ["Metrics.RegistrationRetiringDuration"] = "cratis.chronicle.registration.retiring.duration",
        ["Metrics.RegistrationValidatingDuration"] = "cratis.chronicle.registration.validating.duration",
        ["Metrics.RegistrationApplyingDuration"] = "cratis.chronicle.registration.applying.duration",
        ["Metrics.RegistrationAdmittingDuration"] = "cratis.chronicle.registration.admitting.duration",
        ["Metrics.JobFailed"] = "cratis.chronicle.job.failed",
        ["Metrics.ObserverJobHandledSteps"] = "cratis.chronicle.observer.job.handled_steps",
        ["Metrics.ObserverJobTotalSteps"] = "cratis.chronicle.observer.job.total_steps",
        ["Metrics.ObserverSubscriberCallDuration"] = "cratis.chronicle.observer.subscriber_call.duration",
        ["Metrics.EventSequenceAppendDuration"] = "cratis.chronicle.event_sequence.append.duration",
        ["Metrics.StorageEventReadBatchEvents"] = "cratis.chronicle.storage.event_read.batch.events",
        ["Metrics.EventSequenceLargeReads"] = "cratis.chronicle.event_sequence.read.large",
        ["Spans.EventSequenceAppend"] = "cratis.chronicle.event_sequence.append",
        ["Spans.EventSequenceAppendMany"] = "cratis.chronicle.event_sequence.append_many",
        ["Spans.ObserverHandle"] = "cratis.chronicle.observer.handle",
        ["Spans.ObserverDeliverPage"] = "cratis.chronicle.observer.deliver_page",
        ["Spans.AppendedEventsQueueEnqueue"] = "cratis.chronicle.appended_events_queue.enqueue",
        ["Spans.AppendedEventsQueueDispatch"] = "cratis.chronicle.appended_events_queue.dispatch",
        ["ClientSpans.EventSequenceAppend"] = "cratis.chronicle.client.event_sequence.append",
        ["ClientSpans.EventSequenceAppendMany"] = "cratis.chronicle.client.event_sequence.append_many",
        ["ClientSpans.UnitOfWorkCommit"] = "cratis.chronicle.client.unit_of_work.commit",
        ["ClientSpans.UnitOfWorkRollback"] = "cratis.chronicle.client.unit_of_work.rollback",
        ["ClientSpans.ReactorHandle"] = "cratis.chronicle.client.reactor.handle",
        ["ClientSpans.ReducerHandle"] = "cratis.chronicle.client.reducer.handle"
    };

    static readonly Dictionary<string, string> _expectedUnits = new()
    {
        ["Metrics.ObserverSuccessfulObservationsUnit"] = "{observation}",
        ["Metrics.ObserverPartitionFailuresUnit"] = "{failure}",
        ["Metrics.ObserverFirstPositionsUnit"] = "{observer}",
        ["Metrics.ObserverPartitionsQuarantinedUnit"] = "{partition}",
        ["Metrics.ObserverPartitionQuarantinesClearedUnit"] = "{partition}",
        ["Metrics.ObserverQuarantinesUnit"] = "{quarantine}",
        ["Metrics.ObserverSuspectedSkippedEventsUnit"] = "{event}",
        ["Metrics.ObserverZeroWorkCatchUpsUnit"] = "{catch_up}",
        ["Metrics.ObserverCatchUpDeferralsUnit"] = "{catch_up}",
        ["Metrics.ObserverClaimDivergencesUnit"] = "{divergence}",
        ["Metrics.ObserverStateWritesUnit"] = "{write}",
        ["Metrics.ObserverStateDirectWritesUnit"] = "{write}",
        ["Metrics.WebhookProbesScheduledUnit"] = "{probe}",
        ["Metrics.WebhookProbeAttemptsUnit"] = "{probe}",
        ["Metrics.WebhookProbeFailuresUnit"] = "{probe}",
        ["Metrics.WebhookProbeSuccessesUnit"] = "{probe}",
        ["Metrics.WebhookProbeResumesUnit"] = "{probe}",
        ["Metrics.WebhookProbesDeferredUnit"] = "{probe}",
        ["Metrics.WebhookProbesSkippedUnit"] = "{probe}",
        ["Metrics.WebhookProbesCancelledUnit"] = "{probe}",
        ["Metrics.WebhookCircuitOpeningsUnit"] = "{opening}",
        ["Metrics.WebhookCircuitRejectionsUnit"] = "{delivery}",
        ["Metrics.EventSequenceAppendedEventsUnit"] = "{event}",
        ["Metrics.EventSequenceDuplicateSequenceNumbersUnit"] = "{event}",
        ["Metrics.EventSequenceNumberCollisionsExhaustedUnit"] = "{append}",
        ["Metrics.EventSequenceAppendFailuresUnit"] = "{event}",
        ["Metrics.EventSequenceConstraintViolationsUnit"] = "{violation}",
        ["Metrics.EventSequenceUnknownAppendOutcomesUnit"] = "{append}",
        ["Metrics.ConstraintIndexesRebuildingUnit"] = "{index}",
        ["Metrics.ConstraintIndexRebuildEndsUnit"] = "{rebuild}",
        ["Metrics.ConstraintIndexUpdateFailuresUnit"] = "{failure}",
        ["Metrics.ConstraintIndexSettledErrorsUnit"] = "{event}",
        ["Metrics.ConstraintIndexPoisonEventsUnit"] = "{event}",
        ["Metrics.ConstraintIndexRepairsUnit"] = "{repair}",
        ["Metrics.ConstraintIndexRefusalsUnit"] = "{append}",
        ["Metrics.ConstraintIndexLagUnit"] = "{event}",
        ["Metrics.AppendedEventsQueueEnqueuedEventsUnit"] = "{event}",
        ["Metrics.AppendedEventsQueueHandledEventsUnit"] = "{event}",
        ["Metrics.AppendedEventsQueueHandlingFailuresUnit"] = "{failure}",
        ["Metrics.AppendedEventsQueueSpilledEventsUnit"] = "{event}",
        ["Metrics.AppendedEventsQueueCatchUpTriggerBudgetExceededUnit"] = "{trigger}",
        ["Metrics.AppendedEventsQueueSuspectedUndeliveredEventsUnit"] = "{event}",
        ["Metrics.AppendedEventsQueueObserverSpillsUnit"] = "{spill}",
        ["Metrics.AppendedEventsQueueDurableSubscriptionDisagreementsUnit"] = "{subscription}",
        ["Metrics.AppendedEventsQueueShadowRoutingDisagreementsUnit"] = "{observer}",
        ["Metrics.AlertFailedTransitionsUnit"] = "{transition}",
        ["Metrics.AlertOpenIncidentsUnit"] = "{incident}",
        ["Metrics.AlertOpenIncidentsAvailableUnit"] = "1",
        ["Metrics.AbandonedDeliveryLateResultsUnit"] = "{result}",
        ["Metrics.AbandonedDeliveryHoldExpirationsUnit"] = "{delivery}",
        ["Metrics.AbandonedDeliveryFenceDurationUnit"] = "s",
        ["Metrics.ConnectedClientCountUnit"] = "{client}",
        ["Metrics.ProjectionCachedGraphsUnit"] = "{graph}",
        ["Metrics.ProjectionPipelinesUnit"] = "{pipeline}",
        ["Metrics.ProjectionFuturesStoredUnit"] = "{future}",
        ["Metrics.ProjectionFuturesResolvedUnit"] = "{future}",
        ["Metrics.ProjectionFuturesStorageRetriesUnit"] = "{attempt}",
        ["Metrics.ProjectionFuturesListReadsUnit"] = "{read}",
        ["Metrics.ProjectionFuturesEntriesReturnedUnit"] = "{future}",
        ["Metrics.ProjectionFuturesPendingUnit"] = "{future}",
        ["Metrics.ProjectionFuturesOldestPendingAgeUnit"] = "s",
        ["Metrics.ProjectionFuturesRejectedCreationCandidatesUnit"] = "{candidate}",
        ["Metrics.StartupPhaseDurationUnit"] = "s",
        ["Metrics.StartupDurationUnit"] = "s",
        ["Metrics.StartupCompletedUnit"] = "1",
        ["Metrics.StartupBackgroundDurationUnit"] = "s",
        ["Metrics.StartupBackgroundUnitsUnit"] = "{unit}",
        ["Metrics.BuildInfoUnit"] = "1",
        ["Metrics.SerializationAppendedEventSchemasUnit"] = "{schema}",
        ["Metrics.TlsCertificateExpiryUnit"] = "s",
        ["Metrics.TlsCertificateReloadFailuresUnit"] = "{reload}",
        ["Metrics.SqlSchemaLockWaitDurationUnit"] = "s",
        ["Metrics.SqlLiveQueryPollFailuresUnit"] = "{poll}",
        ["Metrics.SqlUpsertRecoveredCollisionsUnit"] = "{collision}",
        ["Metrics.SqlEncryptionKeyIdentifiersRefusedUnit"] = "{operation}",
        ["Metrics.SqlCompositeKeyStampFailuresUnit"] = "{failure}",
        ["Metrics.SqlCompositeKeyCollisionsUnit"] = "{collision}",
        ["Metrics.ObserverFailedPartitionsUnit"] = "{partition}",
        ["Metrics.ObserverQuarantinedPartitionsUnit"] = "{partition}",
        ["Metrics.ObserverRunningStateUnit"] = "1",
        ["Metrics.ObserverResidentUnit"] = "{observer}",
        ["Metrics.ObserverLagDistanceUnit"] = "{event}",
        ["Metrics.ObserverStalledUnit"] = "1",
        ["Metrics.ObserverDormantUnit"] = "{observer}",
        ["Metrics.ObserverDormantReleasesUnit"] = "{observer}",
        ["Metrics.ObserverDormantWakesUnit"] = "{wake}",
        ["Metrics.ObserverDormantWakesDelayedUnit"] = "{wake}",
        ["Metrics.ObserverDormantResumesUnit"] = "{resume}",
        ["Metrics.ObserverDormantSafetyNetChecksUnit"] = "{check}",
        ["Metrics.ObserverStuckBehindUnit"] = "{observer}",
        ["Metrics.JobRunningUnit"] = "{job}",
        ["Metrics.GrainCallsRunningUnit"] = "{call}",
        ["Metrics.GrainCallsPendingUnit"] = "{call}",
        ["Metrics.GrainCallsPendingByOperationUnit"] = "{call}",
        ["Metrics.GrainCallsOldestPendingAgeUnit"] = "s",
        ["Metrics.KernelLoadStatusUnit"] = "1",
        ["Metrics.GrpcStreamsOpenUnit"] = "{stream}",
        ["Metrics.RegistrationPendingUnit"] = "{registration}",
        ["Metrics.RegistrationOldestPendingAgeUnit"] = "s",
        ["Metrics.RegistrationReceivedUnit"] = "{registration}",
        ["Metrics.RegistrationDefinitionsReceivedUnit"] = "{definition}",
        ["Metrics.RegistrationOutcomesUnit"] = "{registration}",
        ["Metrics.RegistrationDeferredCompletionsUnit"] = "{registration}",
        ["Metrics.RegistrationDurationUnit"] = "s",
        ["Metrics.RegistrationDetectingDurationUnit"] = "s",
        ["Metrics.RegistrationEngineDurationUnit"] = "s",
        ["Metrics.RegistrationSubscribingDurationUnit"] = "s",
        ["Metrics.RegistrationRetiringDurationUnit"] = "s",
        ["Metrics.RegistrationValidatingDurationUnit"] = "s",
        ["Metrics.RegistrationApplyingDurationUnit"] = "s",
        ["Metrics.RegistrationAdmittingDurationUnit"] = "s",
        ["Metrics.JobFailedUnit"] = "{job}",
        ["Metrics.ObserverJobHandledStepsUnit"] = "{step}",
        ["Metrics.ObserverJobTotalStepsUnit"] = "{step}",
        ["Metrics.ObserverSubscriberCallDurationUnit"] = "s",
        ["Metrics.EventSequenceAppendDurationUnit"] = "s",
        ["Metrics.StorageEventReadBatchEventsUnit"] = "{event}",
        ["Metrics.EventSequenceLargeReadsUnit"] = "{read}"
    };

    static string Render(IEnumerable<KeyValuePair<string, string>> names) =>
        string.Join('\n', names.OrderBy(_ => _.Key, StringComparer.Ordinal).Select(_ => $"{_.Key}={_.Value}"));

    [Fact]
    void should_publish_exactly_the_pinned_names() =>
        Render(_names.Where(_ => !IsUnit(_.Key))).ShouldEqual(Render(_expected));

    [Fact]
    void should_publish_exactly_the_pinned_units() =>
        Render(_names.Where(_ => IsUnit(_.Key))).ShouldEqual(Render(_expectedUnits));

    [Fact]
    void should_name_metrics_and_spans_in_the_convention_format() =>
        _names.Where(_ => !IsUnit(_.Key) && !_.Key.StartsWith("Attributes.")).All(_ => NameFormat.IsMatch(_.Value)).ShouldBeTrue();

    [Fact]
    void should_name_attribute_keys_in_the_convention_format() =>
        In("Attributes").All(_ => AttributeFormat.IsMatch(_.Value)).ShouldBeTrue();

    [Fact]
    void should_have_unique_metric_names() =>
        In("Metrics").Select(_ => _.Value).Distinct().Count().ShouldEqual(In("Metrics").Count());

    [Fact]
    void should_have_unique_span_names() =>
        In("Spans").Select(_ => _.Value).Distinct().Count().ShouldEqual(In("Spans").Count());

    [Fact]
    void should_have_unique_client_span_names() =>
        In("ClientSpans").Select(_ => _.Value).Distinct().Count().ShouldEqual(In("ClientSpans").Count());

    [Fact]
    void should_have_unique_attribute_keys() =>
        In("Attributes").Select(_ => _.Value).Distinct().Count().ShouldEqual(In("Attributes").Count());

    [Fact]
    void should_not_reuse_a_metric_name_as_an_attribute_key() =>
        In("Attributes").Select(_ => _.Value).Intersect(In("Metrics").Select(_ => _.Value)).ShouldBeEmpty();

    [Fact]
    void should_not_publish_kernel_names_under_the_client_prefix() =>
        In("Metrics").Concat(In("Spans")).Any(_ => _.Value.StartsWith("cratis.chronicle.client.")).ShouldBeFalse();

    [Fact]
    void should_publish_client_span_names_under_the_client_prefix() =>
        In("ClientSpans").All(_ => _.Value.StartsWith("cratis.chronicle.client.")).ShouldBeTrue();

    [Fact]
    void should_not_end_metric_names_with_total() =>
        In("Metrics").Any(_ => _.Value.EndsWith("_total")).ShouldBeFalse();

    [GeneratedRegex(@"^cratis\.chronicle(\.[a-z][a-z0-9_]*)+$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NameFormat { get; }

    [GeneratedRegex(@"^cratis(\.[a-z][a-z0-9_]*)+$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AttributeFormat { get; }
}
