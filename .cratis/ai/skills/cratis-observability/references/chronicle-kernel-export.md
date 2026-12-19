<!-- cratis-ai-managed: skills/cratis-observability/references/chronicle-kernel-export.md -->
# Chronicle kernel export

## Contents

- Export
- Kernel options
- Event source ids
- Kernel spans
- Metric names
- Kernel metrics
- Memory metrics
- Open incident queries
- Federation metrics
- Observer failure logs
- Local viewer

The kernel is configured in its own deployment: application telemetry setup never exports kernel signals.

## Export

The kernel exports each signal over OTLP only when an endpoint is configured for it: `OTEL_EXPORTER_OTLP_ENDPOINT` enables traces, metrics and logs; `OTEL_EXPORTER_OTLP_{TRACES,METRICS,LOGS}_ENDPOINT` enables one signal. The `OTEL_EXPORTER_OTLP` configuration section (environment `OTEL_EXPORTER_OTLP__Endpoint`) also counts. Without any of them the kernel exports nothing. It always reports `service.name=Chronicle`.

| Signal | Collected |
| --- | --- |
| Traces | Source `Cratis.Chronicle`, ASP.NET Core server spans and HttpClient spans; Orleans sources (`Microsoft.Orleans.Runtime`, `Microsoft.Orleans.Application`) only with `OrleansTracing`; outbound gRPC client spans only with `GrpcClientTracing` |
| Metrics | Meters `Cratis.Chronicle`, `Cratis.Chronicle.Federation`, `Microsoft.Orleans`, `Grpc.AspNetCore.Server`, plus ASP.NET Core, HttpClient and runtime meters |
| Logs | The kernel log pipeline |

Server spans are not created for streaming gRPC methods, the connection keep-alive call or the health-check endpoint, so observer delivery streams never produce one long span.

## Kernel options

The `Telemetry` section of the kernel configuration (root of `chronicle.json`, or environment `Cratis__Chronicle__Telemetry__<Name>`). Restart the kernel after changing them.

| Option | Default | Effect |
| --- | --- | --- |
| `EventSourceIdTracing` | `Hashed` with a random per-process key | `Raw`, `Hashed` or `Omitted`: how event source ids appear on kernel spans |
| `EventSourceIdHashKey` | not set | Key for stable hashes across restarts and instances; at least 32 characters, from a secret store. Setting `Hashed` explicitly, or any key, without a valid key fails validation before startup |
| `OrleansTracing` | `false` | Exports Orleans runtime and grain-call spans; trace context propagates either way |
| `GrpcClientTracing` | `false` | Adds spans for the kernel's own outbound gRPC calls; check it first when span volume is high |
| `MetricNames` | `Legacy` | Naming of kernel metrics that have two forms: `Legacy`, `Convention` or `Both` (see Metric names) |
| `MongoDBCommandMetrics` | `false` | Records MongoDB command and connection-pool metrics |
| `MongoDBSlowCommandThreshold` | 1 second | Logs MongoDB commands slower, or in flight longer, than this; zero or below disables; needs `MongoDBCommandMetrics` |
| `MongoDBSlowCommandLogInterval` | 1 minute | Throttle window per command and collection class, and the in-flight report period; below 1 second uses the default |
| `MetricSeriesLimit` | `500` (`1000` with `MongoDBCommandMetrics`) | Series per metric instrument before the SDK folds the excess into one overflow series; values below 1 use the default |

`Alerts:IncidentMetricsEnabled` (default `true`) registers the open alert incident gauges; set it to `false` on every silo and restart to turn them off.

A series keeps its slot until the process stops, so an instrument's series count is the number of observers it ever reported while the kernel ran (every observer that delivered anything, for the successful-observations counter). Raise `MetricSeriesLimit` before that number is reached: the overflow series carries only `otel.metric.overflow=true` and cannot be attributed.

## Event source ids

The kernel hashes by default with a random key per process, so hashes change on restart and differ between instances. Client defaults are per SDK; each process is configured separately.

- `Omitted` sends no identifier.
- `Hashed` is HMAC-SHA256 over the id, truncated to 32 lowercase hex characters. For cross-process correlation, configure the same `EventSourceIdHashKey` on every kernel instance and on clients whose hashes match the kernel's.
- `Raw` exports the identifier unchanged.

These options govern spans only; logs are not redacted by them and no metric carries an event source id.

## Kernel spans

| Span | Kind | Meaning |
| --- | --- | --- |
| `cratis.chronicle.event_sequence.append` | Internal | One append; carries `cratis.chronicle.append.outcome` |
| `cratis.chronicle.event_sequence.append_many` | Internal | One batch append; carries `cratis.chronicle.append.outcome` |
| `cratis.chronicle.observer.handle` | Internal | One delivery of events to an observer |
| `cratis.chronicle.reactors.register`, `cratis.chronicle.reducers.register` | Server | A client registering reactors or reducers |

Kernel spans set both attribute spellings: `cratis.event_store.name`, `cratis.event_store.namespace`, `cratis.event_sequence.id`, `cratis.event_source.type`, `cratis.event_source.id` (per the mode), `cratis.event_type.id`, `cratis.chronicle.connection.id`, each also under its run-together form (`cratis.eventstore.name`, `cratis.eventsource.id` and so on), plus `cratis.observer.id`, `cratis.observer.type` and `cratis.event.count`. Query the underscore forms: they match Convention-mode client spans too.

## Metric names

Metrics that have a legacy form follow `MetricNames`:

| Mode | Published |
| --- | --- |
| `Legacy` | Legacy names, mostly hyphenated (`chronicle-observer-partitions-failed`), with their own attribute keys |
| `Convention` | `cratis.chronicle.*` names with units and the shared `cratis.*` keys; legacy-only instruments disappear |
| `Both` | Both sets, for migrating dashboards only; never sum them |

Gauges and histograms without a legacy form are always published under their `cratis.chronicle.*` name, whatever the mode. Prometheus names depend on backend translation: check the exposed name before writing a query.

## Kernel metrics

Names below drop the `cratis.chronicle.` prefix. Observer instruments carry event store, namespace, event sequence and observer id, never a partition or event source.

| Convention name | Legacy name | Meaning |
| --- | --- | --- |
| `observer.successful_observations` | `chronicle-observer-successful-observations` | Events an observer handled |
| `observer.partition_failures` | `chronicle-observer-partitions-failed` | Failed handling attempts, initial or retried |
| none | `chronicle-observer-partition-retry-attempts` | Failed handling attempts, including the initial failure, recorded after delivery fencing succeeds; not retries that ran or were scheduled (`Legacy` and `Both` only) |
| `observer.partitions_quarantined` | `chronicle-observer-partitions-quarantined` | Partitions given up on |
| `observer.partition_quarantines_cleared` | `chronicle-observer-partition-quarantines-cleared` | Quarantined partitions released |
| `observer.quarantines` | `chronicle-observer-quarantined` | Whole observers quarantined |
| `observer.suspected_skipped_events` | `chronicle-observer-events-suspected-skipped` | Live events an observer's position moved past without a delivery covering them; a suspicion, alert on new positive series or increases |
| `observer.zero_work_catch_ups` | `chronicle-observer-zero-work-catch-ups` | Catch-ups that ended without moving the observer |
| `observer.claim_divergences` | `chronicle-observer-claim-divergences` | Partition-claim divergences during replay or catch-up |
| `observer.catch_up_deferrals` | `chronicle-observer-catch-up-deferrals` | Catch-ups deferred |
| `event_sequence.appended_events` | `chronicle-event-sequences-appended-events` | Events appended |
| `event_sequence.append_failures` | `chronicle-event-sequences-failed-appended-events` | Appends that failed |
| `event_sequence.constraint_violations` | `chronicle-event-sequences-constraint-violations` | Appends rejected by a constraint |
| `event_sequence.unknown_append_outcomes`, `event_sequence.duplicate_sequence_numbers` | `chronicle-event-sequences-append-outcomes-unknown`, `chronicle-event-sequences-duplicate-event-sequence-numbers` | Appends with an unsettled outcome; sequence number collisions |
| `appended_events_queue.*` | `chronicle-appended-events-queue-*` | Live delivery queue: enqueued, handled, handling failures, spills to catch-up, suspected undelivered events |
| `alert.failed_transitions` | `chronicle-alert-transitions-failed` | Observer alert state changes that could not be recorded |
| `alert.open_incidents`, `alert.open_incidents_available` | `chronicle-alerts-open-incidents`, `chronicle-alerts-open-incidents-available` | Open incidents per observer, condition and severity; whether this process owns a fresh snapshot |
| `connected_client.count` | `chronicle-connected-clients` | Connected clients |
| `webhook.*`, `abandoned_delivery.*`, `observer.dormant_*` | legacy twins | Webhook probes and circuit, client observers that stopped answering, dormant observer wakes and releases |
| `constraint_index.*`, `sql.*` | legacy twins | Constraint index rebuilds, lag and failures; SQL sink failures and collisions |

Always under the convention name:

| Name | Meaning |
| --- | --- |
| `observer.failed_partitions`, `observer.quarantined_partitions` | Failing and quarantined partitions now, only for observers that have any |
| `observer.running_state` | 1 while an observer is quarantined or suspended, tagged with the state |
| `observer.lag_distance`, `observer.stalled` | Sequence slots behind the tail, and stalled (1) or not (0), as last sampled |
| `observer.resident`, `observer.dormant` | Observers resident per type and state; observers held dormant |
| `job.running`, `job.failed`, `observer.job.handled_steps`, `observer.job.total_steps` | Running jobs, failed jobs by type, catch-up and replay progress |
| `event_sequence.append.duration` | Append latency histogram, seconds |
| `grain.calls.running`, `grain.calls.pending`, `grain.calls.oldest_pending_age` | Grain call pressure per grain type and event store |
| `kernel.load_status` | 0 accepting, 1 degraded, 2 recovering |
| `grpc.streams.open` | Streaming gRPC calls served |
| `registration.pending`, `registration.oldest_pending_age` | Registrations accepted and not yet applied |
| `projection.cached_graphs`, `projection.pipelines` | Projection engine caches |
| `reducer.state_size` | Reducer read-model state size, bytes |

`chronicle.observers.unseen_removed` counts client observers removed after no client subscribed for the configured period; `chronicle.protected_values.unrecoverable` counts unrecoverable protected values.

Abnormal-only gauges report an observer only while it needs attention, report zero briefly after it recovers, then stop.

### Alert rules for observer failures

- **Choose by meaning.** Page on partitions quarantined (out of retries, needs a person) and observer quarantines. Partition failures count every failed attempt, retries included, so use them only for warnings.
- **New series start at 1.** Failure counters create a series on the first failure with no preceding zero. For each counter, alert on an increase in the window **or** a positive series that was absent at the start of the window. Aggregate both branches to the same observer labels; use just one published name for each counter.
- **Counters say "recently", not "still".** A counter alert resolves once its window passes even if the partition is still stuck, and counters reset when the kernel restarts (`increase()` handles resets).
- **Gaps in your monitoring data raise false alerts.** The absent-at-window-start branch fires for every series that has ever failed after any gap in your own data: a Prometheus or collector restart, a scrape outage, or series dropped by retention. A `for:` clause does not help, because the condition stays true for the whole window. Inhibit these alerts while monitoring recovers, for example with an alert on the Prometheus job's `time() - process_start_time_seconds < 1800` used as an Alertmanager inhibit source.
- **For current state, use the open-incidents gauge**: `chronicle-alerts-open-incidents` under the default `Legacy` names (Prometheus: `chronicle_alerts_open_incidents`), `alert.open_incidents` under `Convention`. Filter on the incident's severity tag (`Severity` under `Legacy`, values `Warning` or `Critical`); it is not the `severity` label of your alert rule. Page only on `Critical`; treat `Warning` as a warning. Aggregate with `max`, never `sum`, because more than one instance can briefly report the same series. Only the instance that owns the snapshot reports the availability gauge, so evaluate it across all instances: fire when `max(chronicle_alerts_open_incidents_available) == 0 or absent(chronicle_alerts_open_incidents_available)`. An empty incidents gauge does not mean no incidents.
- **Look up the exported names in the backend before writing rules.** Legacy names gain `_total` through the Prometheus translation, and a name-prefix selector such as `{__name__=~"chronicle_observer_partitions_quarantined.*"}` also matches older kernels' long names.

## Memory metrics

The kernel reports its own memory under `cratis.chronicle.memory.*` on the `Cratis.Chronicle` meter, whatever `MetricNames` says. The process instruments register when the kernel starts. The `budget.*` instruments register only when the kernel first uses the memory budget, so their absence on a kernel that has not yet needed the budget is not a fault. As with every kernel metric, they are exported only when a metrics OTLP endpoint is configured. Use them, together with `observer.resident`, to size the kernel container from its measured peak; the sizing procedure is in `cratis-chronicle-deploy-kernel`, `references/container-and-kubernetes.md`. Names below drop the `cratis.chronicle.memory.` prefix; sizes are bytes.

| Name | Meaning |
| --- | --- |
| `working_set` | Physical memory of the process, managed and unmanaged |
| `available` | Memory the garbage collector considers available to the process, as limited by the machine, the container or a heap hard limit; it is not necessarily the container limit |
| `load` | Memory in use on the machine or in the container, as the garbage collector sees it |
| `committed` | Memory the garbage collector holds from the system |
| `heap_size`, `fragmentation` | Managed heap size and its fragmented bytes after the last collection |
| `generation_size`, `generation_fragmentation` | The same two per heap generation; attribute `generation` is `gen0`, `gen1`, `gen2`, `loh` or `poh` |
| `allocated` | Counter of bytes allocated on the managed heap; its rate is the allocation rate |
| `collections`, `gen2_collections` | Counters of garbage collections per `generation` (`gen0`, `gen1`, `gen2`), and of full collections |
| `pause_duration`, `pause_time_ratio` | Counter of seconds paused for garbage collection (its rate is pause time per second); percentage of time paused |
| `budget.capacity`, `budget.reserved` | Total bytes the memory budget allows at the moment, before reservations are subtracted, and bytes reserved. `reserved` can exceed `capacity` (capacity follows memory pressure and can drop, and a reservation is let through after the maximum wait); there is then no room left, not negative room |
| `budget.waiting`, `budget.queued`, `budget.overcommitted` | Reservations waiting now; counters of reservations that had to wait, and of those let through after the maximum wait |
| `budget.wait_time` | Histogram of how long a reservation waited before it was let through, milliseconds; recorded when the wait ends, so it says nothing about reservations still waiting |

- **Live against retained memory**: `committed` is what the collector holds for the whole heap, every generation including `loh` and `poh`. Compare it with `heap_size` minus `fragmentation`, read after full collections (`gen2_collections` advancing): that difference approximates memory the collector holds beyond live objects. Do not compare `committed` with `gen2` alone, because live objects in the large-object or pinned-object heap would then look like retained memory. To find where growth is, watch `generation_size` per generation across full collections; a generation that keeps growing points to a leak.
- **Queuing for memory**: `budget.waiting` is the current queue; staying above zero means large reductions are waiting for room now. `budget.wait_time` covers only waits that ended in the reservation being let through, so rising values show how long past reductions queued, and a rising `budget.overcommitted` shows waits that hit the maximum. Raise the container memory limit, or tune the memory budget (options in `cratis-chronicle-deploy-kernel`, `references/configuration.md`).

## Open incident queries

The open-incidents gauge is the default for alert rules. Use the kernel's alert incident queries when a dashboard or paging tool needs the incidents themselves: which observer and partition, which condition, since when. They are read-only queries on the kernel's HTTP API. When kernel authentication is disabled, they are open to any caller that can reach the API. When it is enabled, the caller must be authenticated, and for an ordinary event store the `chronicle.alerts.read` capability is evaluated for the event store, and the namespace when given, that the query asks about. By default a missing grant on an ordinary event store is audited, not refused; it is refused once store entitlements are enforced. Queries against the System event store do not use this capability; they follow the kernel's separate access policy for that store. The same three queries exist on the kernel's gRPC alerts service; the Go client's helpers for them are in `cratis-chronicle-inspect-observer`.

| Route | Arguments | Fields in `data` |
| --- | --- | --- |
| `/api/alerts/get-open-incidents` | `eventStore` (required); optional `namespace`, `observerId`, `condition`, `minimumSeverity`, `limit`, `afterRaisedSequenceNumber`, `afterIncidentId` | `status`, `items`, `next` |
| `/api/alerts/get-open-incident` | `eventStore` and `incidentId` (required); optional `namespace` | `status`, `incident` |
| `/api/alerts/get-open-incident-counts` | `eventStore` (required); optional `namespace` | `status`, `counts` |

The HTTP response is the Arc query result envelope; the fields in the last column are inside its `data`, not at the top level.

- **Scope**: `eventStore` is the affected event store and is always required; there is no query across stores. Omitting `namespace` covers every namespace of that store. Over HTTP, names match case-sensitively; the gRPC service first resolves a supplied namespace to its stored casing.
- **Filters**: `minimumSeverity` keeps incidents at or above that severity (`Critical` ranks above `Warning`). `condition` takes the condition name, for example `partition-retries-exhausted`.
- **Incident**: its id, target (including the partition for partition conditions), condition, severity, evidence, raise and last-change times, and raise and last-transition sequence numbers.
- **Counts** cover every matching open incident, grouped by namespace, condition and severity; they are not counts of a page.
- **Read `status` first.** Only with `Ready` does an empty result, or an absent `incident`, mean that no matching incident was materialized when the query ran; a cleared incident is also absent. Readiness is sampled and tolerates work in flight, so an incident raised a moment ago can still be missing. `CatchingUp` and `Degraded` results can be partial or stale. A storage failure fails the query; it never returns an empty result.
- **Paging**: pages are ordered by raise sequence number, then incident id. `limit` defaults to 100 (also when `0`), is capped at 500, and a negative value is rejected. When `next` is present, send its `raisedSequenceNumber` as `afterRaisedSequenceNumber` and its `incidentId` as `afterIncidentId`, with scope and filters unchanged. Always send both: without `afterIncidentId` the sequence number is ignored and paging starts over.
- **No snapshot** spans pages, or a page and the counts. An incident raised again after clearing gets a new raise position, so it can appear again or disappear during a traversal; treat a full traversal as approximate.

Anti-patterns: polling these queries instead of alerting on the gauge; treating an empty non-`Ready` result as "no incidents"; using them as a history of failures, since cleared incidents are not returned and the kernel sends no notification.

## Federation metrics

Producer counters use the `Cratis.Chronicle.Federation` meter and the `chronicle.federation.link` dimension (`unknown` when a denial cannot be attributed). Use them to distinguish delivery pressure from throttling, authorization and data-protection decisions.

| Instrument | Meaning |
| --- | --- |
| `chronicle.federation.events.delivered` | Events served to peers |
| `chronicle.federation.bytes.delivered` | Event content bytes served |
| `chronicle.federation.pulls.throttled` | Pulls refused by the link rate limit |
| `chronicle.federation.pulls.denied` | Pulls refused because authentication or authorization failed |
| `chronicle.federation.events.skipped.protected` | Events excluded because their type carries protected personal data |

Consumer metrics use the `Cratis.Chronicle` meter and the `binding` dimension. Compare pulled and appended counters with skips and errors, and use lag to see whether the binding is catching up.

| Instrument | Meaning |
| --- | --- |
| `chronicle.federation.consumer.events.pulled` | Events fetched from the producer |
| `chronicle.federation.consumer.events.appended` | Events appended to the local inbox |
| `chronicle.federation.consumer.events.skipped` | Pulled events not appended, tagged by `reason`: `own-origin`, `duplicate` or `filtered` |
| `chronicle.federation.consumer.errors` | Pull or append failures, tagged by `kind` |
| `chronicle.federation.consumer.lag` | Gauge of how many events the binding is behind |

## Observer failure logs

The first failure of a partition logs a Warning with the error type. Repeated attempts and the exception messages and stack trace log at Debug; enable Debug for the observer category only, briefly, because details can contain personal data.

## Local viewer

The Aspire dashboard image `mcr.microsoft.com/dotnet/aspire-dashboard` serves its UI on 18888 and receives OTLP/gRPC on container port 18889. Run it locally mapping host 18888 to 18888 and host 4317 to container 18889, then point both the application and the kernel at `http://localhost:4317` (from a kernel container, use the viewer's service name instead of `localhost`). Its anonymous-access setting is for local machines only; never publish its ports.
