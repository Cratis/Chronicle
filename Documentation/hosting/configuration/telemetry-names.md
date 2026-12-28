---
title: Telemetry names
description: Opt into Chronicle's shared Cratis OpenTelemetry metric and span names, map legacy attributes, and plan kernel and client naming migrations separately.
---

Chronicle preserves existing kernel metric names and metadata by default (`Telemetry:MetricNames=Legacy`). Opt into `Telemetry:MetricNames=Convention` to publish metrics under `cratis.chronicle.*`, with UCUM units and shared attribute keys. The public .NET registry is the `WellKnownTelemetryAttributes`, `WellKnownMetricNames`, `WellKnownSpanNames` and `WellKnownClientSpanNames` classes in `Cratis.Chronicle.Diagnostics`. Client metrics will use `cratis.chronicle.client.*`; this change does not add client metrics.

## Compatibility and migration

Choose the kernel's metric naming mode independently of client `Telemetry:SpanNames`:

| `Telemetry:MetricNames` | Published instruments |
| --- | --- |
| `Legacy` (default) | Existing names, units, descriptions, and attribute keys only |
| `Convention` (opt-in) | Convention names, UCUM units, and shared attribute keys only |
| `Both` (opt-in migration mode) | Both precreated sets, with each measurement recorded once to each set |

Both is intended for comparing old and new dashboards during migration. It increases telemetry volume and series count. Do not sum both series: they represent the same measurements. Switch dashboard queries and alerts to the new names and dimensions together, then switch to Convention. Instrument selection happens once when a producer is constructed; recording does not translate names or dimension keys. Restart the kernel when changing the mode.

Convention is planned to become the default in the next major version, when legacy metric names and keys are planned for removal. Legacy span keys are also deprecated for removal in the next major version.

The retry-attempt counter is an exception: `chronicle-observer-partition-retry-attempts` remains at its original recording point, after delivery fencing succeeds. It has no convention counterpart and is published only in Legacy and Both modes. Use `cratis.chronicle.observer.partition_failures` to count failed handling attempts. If recording a fence throws, a failure is counted but a retry attempt is not.

Metric names below are raw OpenTelemetry names. Prometheus exporters typically replace dots with underscores and append `_total` to counters. Never include `_total` in the instrument name. Exporter translation settings can affect the final query spelling.

## Kernel metrics

Every convention suffix in this table has the prefix `cratis.chronicle.`. Legacy names are complete. Brace units count the named entity; `s` is seconds and `1` is dimensionless.

| Convention suffix | Unit | Legacy instrument |
| --- | --- | --- |
| `observer.successful_observations` | `{observation}` | `chronicle-observer-successful-observations` |
| `observer.partition_failures` | `{failure}` | `chronicle-observer-partitions-failed` |
| `observer.first_positions` | `{observer}` | `chronicle-observer-first-positions` |
| `observer.partitions_quarantined` | `{partition}` | `chronicle-observer-partitions-quarantined` |
| `observer.partition_quarantines_cleared` | `{partition}` | `chronicle-observer-partition-quarantines-cleared` |
| `observer.quarantines` | `{quarantine}` | `chronicle-observer-quarantined` |
| `observer.suspected_skipped_events` | `{event}` | `chronicle-observer-events-suspected-skipped` |
| `observer.zero_work_catch_ups` | `{catch_up}` | `chronicle-observer-zero-work-catch-ups` |
| `observer.catch_up_deferrals` | `{catch_up}` | `chronicle-observer-catch-up-deferrals` |
| `observer.claim_divergences` | `{divergence}` | `chronicle-observer-claim-divergences` |
| `observer.state_writes` | `{write}` | `chronicle-observer-state-writes` |
| `observer.state_direct_writes` | `{write}` | `chronicle-observer-state-direct-writes` |
| `observer.dormant_releases` | `{observer}` | `chronicle-observer-dormant-releases` |
| `observer.dormant_wakes` | `{wake}` | `chronicle-observer-dormant-wakes` |
| `observer.dormant_wakes_delayed` | `{wake}` | `chronicle-observer-dormant-wakes-delayed` |
| `observer.dormant_safety_net_checks` | `{check}` | `chronicle-observer-dormant-safety-net-checks` |
| `observer.dormant_resumes` | `{resume}` | `chronicle-observer-dormant-resumes` |
| `webhook.probes_scheduled` | `{probe}` | `chronicle-webhook-probe-scheduled` |
| `webhook.probe_attempts` | `{probe}` | `chronicle-webhook-probe-attempts` |
| `webhook.probe_failures` | `{probe}` | `chronicle-webhook-probe-failures` |
| `webhook.probe_successes` | `{probe}` | `chronicle-webhook-probe-successes` |
| `webhook.probe_resumes` | `{probe}` | `chronicle-webhook-probe-resumes` |
| `webhook.probes_deferred` | `{probe}` | `chronicle-webhook-probe-deferred` |
| `webhook.probes_skipped` | `{probe}` | `chronicle-webhook-probe-skipped` |
| `webhook.probes_cancelled` | `{probe}` | `chronicle-webhook-probe-cancelled` |
| `webhook.circuit_openings` | `{opening}` | `chronicle-webhook-circuit-opened` |
| `webhook.circuit_rejections` | `{delivery}` | `chronicle-webhook-circuit-rejected` |
| `event_sequence.appended_events` | `{event}` | `chronicle-event-sequences-appended-events` |
| `event_sequence.duplicate_sequence_numbers` | `{event}` | `chronicle-event-sequences-duplicate-event-sequence-numbers` |
| `event_sequence.sequence_number_collisions_exhausted` | `{append}` | `chronicle-event-sequences-sequence-number-collisions-exhausted` |
| `event_sequence.append_failures` | `{event}` | `chronicle-event-sequences-failed-appended-events` |
| `event_sequence.constraint_violations` | `{violation}` | `chronicle-event-sequences-constraint-violations` |
| `event_sequence.unknown_append_outcomes` | `{append}` | `chronicle-event-sequences-append-outcomes-unknown` |
| `constraint_index.update_failures` | `{failure}` | `chronicle-event-sequences-constraint-index-update-failures` |
| `constraint_index.settled_errors` | `{event}` | `chronicle-event-sequences-constraint-index-settled-errors` |
| `constraint_index.poison_events` | `{event}` | `chronicle-event-sequences-constraint-index-poison-events` |
| `constraint_index.repairs` | `{repair}` | `chronicle-event-sequences-constraint-index-repairs` |
| `constraint_index.refusals` | `{append}` | `chronicle-event-sequences-constraint-index-refusals` |
| `constraint_index.lag` | `{event}` | `chronicle-event-sequences-constraint-index-lag` |
| `constraint_index.rebuilding` | `{index}` | `chronicle-event-sequences-constraint-indexes-rebuilding` |
| `constraint_index.rebuild_ends` | `{rebuild}` | `chronicle-event-sequences-constraint-index-rebuild-ends` |
| `appended_events_queue.enqueued_events` | `{event}` | `chronicle-appended-events-queue-events-enqueued` |
| `appended_events_queue.handled_events` | `{event}` | `chronicle-appended-events-queue-events-handled` |
| `appended_events_queue.handling_failures` | `{failure}` | `chronicle-appended-events-queue-events-handling-failures` |
| `appended_events_queue.spilled_events` | `{event}` | `chronicle-appended-events-queue-events-spilled-to-catchup` |
| `appended_events_queue.catch_up_trigger_budget_exceeded` | `{trigger}` | `chronicle-appended-events-queue-catchup-trigger-budget-exceeded` |
| `appended_events_queue.suspected_undelivered_events` | `{event}` | `chronicle-appended-events-queue-suspected-undelivered-events` |
| `appended_events_queue.observer_spills` | `{spill}` | `chronicle-appended-events-queue-observers-spilled-to-catchup` |
| `appended_events_queue.durable_subscription_disagreements` | `{subscription}` | `chronicle-appended-events-queue-durable-subscription-disagreements` |
| `appended_events_queue.shadow_routing_disagreements` | `{observer}` | `chronicle-appended-events-queue-shadow-routing-disagreements` |
| `alert.failed_transitions` | `{transition}` | `chronicle-alert-transitions-failed` |
| `alert.open_incidents` | `{incident}` | `chronicle-alerts-open-incidents` |
| `alert.open_incidents_available` | `1` | `chronicle-alerts-open-incidents-available` |
| `abandoned_delivery.late_results` | `{result}` | `abandoned-delivery-late-results` |
| `abandoned_delivery.hold_expirations` | `{delivery}` | `abandoned-delivery-hold-expirations` |
| `abandoned_delivery.fence_duration` | `s` | `abandoned-delivery-fence-duration` |
| `connected_client.count` | `{client}` | `chronicle-connected-clients` |
| `sql.schema_lock.wait_duration` | `s` | `chronicle-sql-schema-lock-wait` |
| `sql.live_query.poll_failures` | `{poll}` | `chronicle-sql-live-query-poll-failures` |
| `sql.upsert.recovered_collisions` | `{collision}` | `chronicle-sql-upsert-collisions-recovered` |
| `sql.encryption_key.refused_identifiers` | `{operation}` | `chronicle-sql-encryption-key-identifiers-refused` |
| `sql.composite_key.stamp_failures` | `{failure}` | `chronicle.sql.composite_key.stamp_failures` |
| `sql.composite_key.collisions` | `{collision}` | `chronicle.sql.composite_key.collisions` |

The meter is `Cratis.Chronicle`, except for the two composite-key instruments, which use `Cratis.Chronicle.Storage.Sql.CompositeKeyShadow`. Scope names do not change.

### Observer state writes

`cratis.chronicle.observer.state_writes` counts successful snapshot saves, tagged by what triggered the save (`cratis.chronicle.observer.state_write_cause`):

| Cause | Trigger |
| --- | --- |
| `debounced_progress` | A skipped-event advance reached the batch threshold or was flushed by the watchdog or deactivation. |
| `in_flight_marker` | A live delivery wrote its in-flight marker. A page writes one marker before dispatch, then can write another per partition before settling the prefetched result. |
| `after_handling` | A live delivery wrote its outcome. This count is an upper bound on cursor advances in this path: deferrals and disconnects can save without advancing. |
| `other` | Transitions and any other untagged save. |

The cause does not describe every change in the snapshot. Any successful save can also carry a pending skipped-event advance.

`cratis.chronicle.observer.state_direct_writes` counts direct MongoDB updates separately, tagged by `cratis.chronicle.observer.state_write_kind`: `running_state_changed_at`, `last_seen` (including first-seen backfill), `ownership_claim`, and `legacy_field_removal`. It counts one per acknowledged update that matched at least one document, not one per document or per database command attempted.

### Metrics without a legacy name

These instruments were added after the convention. They have no legacy name and are published under their convention name and shared attribute keys in every `Telemetry:MetricNames` mode, `Legacy` included. [OpenTelemetry](open-telemetry.md#observer-state-jobs-and-append-latency) describes what they report.

| Convention suffix | Unit |
| --- | --- |
| `observer.failed_partitions` | `{partition}` |
| `observer.quarantined_partitions` | `{partition}` |
| `observer.running_state` | `1` |
| `observer.resident` | `{observer}` |
| `observer.lag_distance` | `{event}` |
| `observer.stalled` | `1` |
| `observer.stuck_behind` | `{observer}` |
| `observer.dormant` | `{observer}` |
| `job.running` | `{job}` |
| `grain.calls.running` | `{call}` |
| `grain.calls.pending` | `{call}` |
| `grain.calls.pending_by_operation` | `{call}` |
| `grain.calls.oldest_pending_age` | `s` |
| `kernel.load_status` | `1` |
| `grpc.streams.open` | `{stream}` |
| `registration.pending` | `{registration}` |
| `registration.oldest_pending_age` | `s` |
| `registration.received` | `{registration}` |
| `registration.definitions_received` | `{definition}` |
| `registration.outcomes` | `{registration}` |
| `registration.deferred_completions` | `{registration}` |
| `registration.duration` | `s` |
| `registration.detecting.duration` | `s` |
| `registration.engine.duration` | `s` |
| `registration.subscribing.duration` | `s` |
| `registration.retiring.duration` | `s` |
| `registration.validating.duration` | `s` |
| `registration.applying.duration` | `s` |
| `registration.admitting.duration` | `s` |
| `job.failed` | `{job}` |
| `observer.job.handled_steps` | `{step}` |
| `observer.job.total_steps` | `{step}` |
| `observer.subscriber_call.duration` | `s` |
| `event_sequence.append.duration` | `s` |
| `storage.event_read.batch.events` | `{event}` |
| `event_sequence.read.large` | `{read}` |
| `projection.cached_graphs` | `{graph}` |
| `projection.pipelines` | `{pipeline}` |
| `startup.phase.duration` | `s` |
| `startup.duration` | `s` |
| `startup.completed` | `1` |
| `startup.background.duration` | `s` |
| `startup.background.units` | `{unit}` |
| `build.info` | `1` |
| `serialization.appended_event_schemas` | `{schema}` |
| `tls.certificate.expiry` | `s` |
| `tls.certificate.reload.failures` | `{reload}` |
| `mongodb.command.duration` | `ms` |
| `mongodb.command.failures` | `{command}` |
| `mongodb.command.in_flight` | `{command}` |
| `mongodb.command.oldest_in_flight_age` | `ms` |
| `mongodb.command.tracking_overflow` | `{command}` |
| `mongodb.pool.checkout_duration` | `ms` |
| `mongodb.pool.checkout_failures` | `{checkout}` |
| `mongodb.client.retained` | `{client}` |

See [MongoDB commands and connection pools](open-telemetry.md#mongodb-commands-and-connection-pools) for the bounded attributes and how to enable these instruments.

`cratis.chronicle.projection.cached_graphs` reports the number of compiled root projection graphs retained in the engine cache on each silo, without per-namespace attributes. The cache retains at most 256 graphs across all event stores and namespaces. Evicted graphs are rebuilt when needed; graphs still held by active pipelines are not included in this count.

`cratis.chronicle.projection.pipelines` reports the number of projection pipelines the kernel retains on each silo. A pipeline that shows no activity for 30 minutes is released together with its handle lock and rebuilt on demand, so the count follows the namespaces that are actually active rather than every namespace that has ever been.

`cratis.chronicle.tls.certificate.expiry` is a gauge of the seconds until the served TLS certificate expires, negative once it has expired. `cratis.chronicle.tls.certificate.reload.failures` counts failed certificate reloads. See [TLS](tls.md).

`cratis.chronicle.serialization.appended_event_schemas` is a gauge of the number of distinct schema texts retained by the Orleans appended event codec on each silo. It has no metric attributes and does not expose schema text.

`observer.successful_observations` now also counts catch-up, replay and retry deliveries, in every mode. Its convention series carry `cratis.replay`. Its legacy series keep their original tags. [OpenTelemetry](open-telemetry.md#successful-observations-include-recovery-work) describes the change.

See [Startup metrics](open-telemetry.md#startup-metrics) and [Kernel build information](open-telemetry.md#kernel-build-information) for these gauges and their attributes.

### Projection futures

These instruments use the `Cratis.Chronicle` meter and are available in every metric naming mode.

| Convention suffix | Type | Unit |
| --- | --- | --- |
| `projection.futures.stored` | Counter | `{future}` |
| `projection.futures.resolved` | Counter | `{future}` |
| `projection.futures.storage_retries` | Counter | `{attempt}` |
| `projection.futures.list_reads` | Counter | `{read}` |
| `projection.futures.entries_returned` | Counter | `{future}` |
| `projection.futures.pending` | Gauge | `{future}` |
| `projection.futures.oldest_pending_age` | Gauge | `s` |
| `projection.futures.rejected_creation_candidates` | Counter | `{candidate}` |

Use the pending count and oldest age together to spot a backlog that is not draining. They report the last observed state, not a live query: an empty sample resets both to zero, and an idle projection's samples may be stale. Compare list reads with entries returned to see how much pending data the kernel reads. Storage retries add `cratis.chronicle.projection.futures.outcome` (`resolved`, `still-pending`, or `failed`); `resolved` here means a retry found a usable key, not that the future was removed. Rejected candidates add `cratis.chronicle.projection.futures.attempt` (`first`, `retry`, or `in-memory-release`). All eight instruments carry `cratis.event_store.name`, `cratis.event_store.namespace`, and `cratis.chronicle.projection.id`. The last key identifies the persisted futures store where applicable: materialization generations that use different stores have separate series.

## Metric attributes

The convention series use only the shared keys below, not both sets of keys on each measurement. Legacy series retain the legacy keys. Event source ids and partition ids remain excluded from metric dimensions in every identifier exposure mode.

| Legacy key | Shared key |
| --- | --- |
| `EventStore` | `cratis.event_store.name` |
| `Namespace` | `cratis.event_store.namespace` |
| `ObserverId` | `cratis.observer.id` |
| `EventSequenceId` | `cratis.event_sequence.id` |
| `eventName` | `cratis.event_type.id` |
| `QueueId` | `cratis.chronicle.appended_events_queue.id` |
| `Reason` | `cratis.chronicle.observer.spill_reason` |
| `Disagreement` | `cratis.chronicle.observer.durable_subscription_disagreement` |
| `divergence` | `cratis.chronicle.observer.claim_divergence` |
| `StateWriteCause` | `cratis.chronicle.observer.state_write_cause` |
| `StateWriteKind` | `cratis.chronicle.observer.state_write_kind` |
| `WakeCause` | `cratis.chronicle.observer.wake_cause` |
| `ResumeOutcome` | `cratis.chronicle.observer.resume_outcome` |
| `SafetyNetOutcome` | `cratis.chronicle.observer.safety_net_outcome` |
| `Condition` | `cratis.chronicle.alert.condition` |
| `Severity` | `cratis.chronicle.alert.severity` |
| `state` | `cratis.chronicle.abandoned_delivery.result_state` |
| `authority` | `cratis.chronicle.webhook.authority` |
| `provider` | `cratis.chronicle.sql.provider` |
| `outcome` | `cratis.chronicle.sql.schema_lock.outcome` |
| `query` | `cratis.chronicle.sql.live_query.name` |
| `kind` | `cratis.chronicle.sql.live_query.failure_kind` |
| `operation` | `cratis.chronicle.sql.upsert.operation` |
| `grain_type` | `cratis.chronicle.grain.type` |

The storage read keys `cratis.chronicle.storage.read.operation`, `cratis.chronicle.storage.kind` and `cratis.chronicle.event_sequence.read.operation` are also convention-only.

The keys `cratis.replay`, `cratis.observer.type`, `cratis.chronicle.observer.subscriber_call.outcome`, `cratis.chronicle.observer.state`, `cratis.chronicle.job.type`, `cratis.chronicle.grain.type`, `cratis.chronicle.grain.method` and `cratis.chronicle.grain.caller` have no legacy key. Instruments with a legacy name never carry them on their legacy series.

## Span names and attributes

Kernel span names already use `cratis.chronicle.*`. Their names and kinds are unchanged. Client operation and display names remain the existing `client.*` names by default. In .NET, set `ChronicleTelemetryOptions.SpanNames` to `ClientSpanNames.Convention` through `WithTelemetry` to opt in, or configure `Telemetry:SpanNames` as `Convention`. The activity source remains `Cratis.Chronicle.Client`. Each operation emits one span, never a legacy and a convention span together.

| Default client span | Convention client span |
| --- | --- |
| `client.event_sequence.append` | `cratis.chronicle.client.event_sequence.append` |
| `client.event_sequence.append_many` | `cratis.chronicle.client.event_sequence.append_many` |
| `client.unit_of_work.commit` | `cratis.chronicle.client.unit_of_work.commit` |
| `client.unit_of_work.rollback` | `cratis.chronicle.client.unit_of_work.rollback` |
| `client.reactor.handle` | `cratis.chronicle.client.reactor.handle` |
| `client.reducer.handle` | `cratis.chronicle.client.reducer.handle` |

Kernel and client spans carry the shared keys alongside their existing keys in either client naming mode. Kernel `cratis.eventstore.name`, `cratis.eventstore.namespace`, `cratis.eventsequence.id`, `cratis.eventsource.type`, `cratis.eventsource.id`, `cratis.eventtype.id`, and `cratis.connection.id` gain `cratis.event_store.name`, `cratis.event_store.namespace`, `cratis.event_sequence.id`, `cratis.event_source.type`, `cratis.event_source.id`, `cratis.event_type.id`, and `cratis.chronicle.connection.id`, respectively. Observer keys already match the convention.

Client `event_store_name`, `namespace_name`, `event_sequence_id`, `event_source_type`, `event_source_id`, and `correlation_id` gain the corresponding shared keys. Reactor and reducer ids gain `cratis.observer.id` and `cratis.observer.type`. [Identifier exposure configuration](telemetry-identifiers.md) applies to both copies of an event source id: hashed values are identical under both keys, and omitted ids appear under neither key.
