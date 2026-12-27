---
name: cratis-observability
description: Use when a Cratis application or Chronicle kernel must export traces, metrics and logs, when one command must be followed from the HTTP request through Arc and the Chronicle client into the kernel, when choosing how event source ids appear in telemetry, when adding, renaming or alerting on published signals, or when writing alert rules for Chronicle observer failures, quarantines or open incidents. Not for reading one observer's position, failures or quarantine state (use cratis-chronicle-inspect-observer).
compatibility: An OpenTelemetry-compatible collector or backend, and access to the runtime configuration of the application and of the Chronicle kernel.
---
<!-- cratis-ai-managed: skills/cratis-observability/SKILL.md -->

# Observe Cratis applications with OpenTelemetry

## Contents

- What it is
- How it behaves at runtime
- Default path
- Capability catalog
- Never record
- Naming application-authored signals
- When something is missing

Names in examples (`orders-api`, `RegisterOrder`) are illustrative.

## What it is

Cratis SDKs expose operation signals through OpenTelemetry or a native telemetry facility. The application host owns the telemetry provider, telemetry wrappers for uninstrumented paths, exporter and service identity. The Chronicle kernel is a separate process with its own telemetry, configured in its deployment.

Use this skill to wire export, follow one operation across processes, protect identifiers and build dashboards and alerts. Choose something else when:

- One observer is behind, failing or quarantined and you need its state now: `cratis-chronicle-inspect-observer`.
- You are declaring the application's own meters and spans in .NET: `cratis-fundamentals-telemetry`.
- You are deploying or sizing the kernel itself: `cratis-chronicle-deploy-kernel`.

## How it behaves at runtime

| Process | Emits | Configured by |
| --- | --- | --- |
| Application host | Host HTTP and application instrumentation, plus Arc operation signals through the project SDK’s telemetry facility | The application |
| Chronicle client, inside the application | Client operation or RPC signals where supported | The application |
| Chronicle kernel | Kernel spans, observer, job and runtime metrics, logs, as service `Chronicle` | The kernel deployment |

- **Export is configured per process.** Libraries do not install exporters. The kernel does not export until an OTLP endpoint is configured for that signal; application export does not enable kernel export.
- **A connected trace needs propagation.** When the host and SDK propagate the request context, the operation and kernel append share a trace. See Trace propagation in your language reference before assuming that they join.
- **Observer delivery is separate work.** The kernel does not store trace context on events. Find deliveries by observer, event store, namespace and event sequence rather than expecting a child of the original append.
- **Trace id and correlation id differ.** Join spans by trace id. Search for related requests, logs and stored events by correlation id wherever the SDK records it.
- **Read status and outcome together.** Rejections are business results, but SDKs differ in how they set span status and record errors. See the operation signals in your language reference before building error-rate rules.
- **Cardinality is bounded.** Only use metric dimensions with bounded value sets. The kernel tags observer metrics with the observer artifact ID, not the partition or event source ID. An SDK series limit may fold excess measurements into an overflow series that cannot be attributed.
- **Failure counters start on first failure.** Alert on increases **or** newly present positive series; a healthy observer has no zero baseline. Page on quarantine counters or on Critical incidents in the open-incidents gauge (aggregated with `max`), not on failed attempts. Inhibit the new-series branch while monitoring recovers from a restart or data gap, because `for:` does not suppress it. Rules: [Chronicle kernel export](references/chronicle-kernel-export.md#alert-rules-for-observer-failures).

## Default path

1. Give each application service a distinct `service.name` in deployment configuration. Use the setup in your language reference to start host telemetry before the first instrumented call, subscribe supported scopes or attach native handlers, and send the signals to your OTLP collector.
2. Choose the event source ID policy separately for the client and the kernel. Prefer omission when an ID can identify someone; where the client cannot omit it, filter before export. Set the kernel OTLP endpoint independently (see [Chronicle kernel export](references/chronicle-kernel-export.md)).
3. Run one `RegisterOrder` command that appends an event. Confirm the request and operation or RPC signals promised in your language reference, and confirm the append in kernel telemetry. Where context propagation is supported, check that both processes share a trace ID. If a signal is missing, follow [troubleshooting](references/troubleshooting.md); configuration alone does not prove export.
4. Inspect exported records for protected data, including exception details and identifiers not covered by the event source ID policy. Build latency and outcome dashboards from the signals available to the host and alert on kernel failure counters and state gauges. Measure signal volume, series counts and collector load before adding instrumentation or increasing sampling.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Capability catalog

The catalog describes mechanisms, not a promise that every SDK implements them. See your language reference for names, options and alternatives, and [Chronicle kernel export](references/chronicle-kernel-export.md) for kernel instruments and settings.

### Host setup and export

| Capability | What it does | Use when |
| --- | --- | --- |
| Host-owned SDK | The host registers a provider, resource, sampler, propagators and exporters | Always: this is the default path |
| One-call Cratis setup (C# only) | Configures the host resource, Cratis subscriptions, OTLP export, sampling, health-check filtering, views and exception logging | Starting a host without an existing telemetry setup |
| Compose with an existing setup (C# only) | Adds Cratis configuration to a host-owned OpenTelemetry builder | The host already configures OpenTelemetry; use instead of the one-call setup |
| Manual scope subscription | Subscribe the Cratis tracer and meter scopes yourself | Wiring the SDK by hand; an unsubscribed scope exports nothing |
| Application-owned scopes | Subscribe the application's own sources and meters next to the Cratis ones | The application declares its own instruments outside the Cratis scopes |
| OpenTelemetry configuration | Sets service identity, resource attributes, exporters, endpoints, sampling and propagation | Configure the host through the settings its SDK honors |
| Cratis metric policies (C# only) | Histogram boundaries in seconds, a per-instrument series limit and per-metric policies | A metric needs other buckets or a different series limit |
| Exception logging control (C# only) | Controls exception detail in Cratis-configured OpenTelemetry logs | Only enable details when needed in a protected environment |

### Arc operation signals

| Capability | What it does | Use when |
| --- | --- | --- |
| Command spans | Spans around a run, a validate-only request and individual pipeline stages where instrumented | Locating where a command spends time or fails |
| Query spans | Spans around query execution, filtering and observable delivery where instrumented | Locating slow or failing queries |
| Identity and controller spans | Identity details resolution; controller-based command and query actions with the route template | Diagnosing identity providers or controller endpoints |
| Outcome attribute | Classifies an operation’s result separately from its span status | Telling a rejection from a failure using the SDK’s outcome values |
| Query transport attribute | How a query was served (snapshot, observable or push transport) | Separating observable from one-shot query load |
| Duration histograms | Times commands and queries by artifact and outcome | Latency dashboards and SLO alerts |
| Outcome counter | Counts command results by outcome | Rates of rejection and error per command |
| Observable query metrics | Open subscriptions, pushes or emissions and subscription lifetime | Capacity and fan-out of observable queries |
| Validation and authorization span events | Records validation results and authorization denials where supported | Explaining why a command was rejected without logging payloads |
| Read-protection counter | Counts read-protection decisions | Auditing protected read models |
| Database client metrics | Connection pool, command and failure gauges and counters for the document database | Diagnosing database pressure from the application |
| Name constants | Published names and outcome values where the SDK exposes constants | Dashboards, alerts and tests written in code |
| Native-telemetry alternative | A host telemetry facility or local recorder can provide operation evidence without built-in OpenTelemetry instruments | Use what your language reference names; never port another SDK's setup |

### Correlation

| Capability | What it does | Use when |
| --- | --- | --- |
| Correlation id per request | Arc resolves a request ID the integration can pass to Chronicle to correlate stored events | Finding one request in logs, spans and stored events |
| Correlation on spans and logs | Records the request ID on supported spans or in log context using SDK-specific keys | Searching a request by its id |
| Correlation in baggage | Carries the correlation ID to downstream services where supported | Propagating business correlation; never add protected values to baggage |
| Unit-of-work correlation | A unit of work can use one correlation ID across its appends | Finding events or a commit associated with one request |

### Chronicle client signals

| Capability | What it does | Use when |
| --- | --- | --- |
| Append spans | Times append and batch append calls; tags depend on the SDK and ID policy | Seeing event store work inside the command's trace |
| Unit-of-work spans | Times commit or rollback where the SDK instruments it | Transactional appends spanning several events |
| Reactor and reducer spans | Times client-side delivery handling where instrumented | Timing client-side observer work |
| Read-side operation spans | Tail and existence checks, reads, redaction, compensation, copy, stream completion, event store retrieval, listing and namespace discovery | Diagnosing reads and maintenance calls |
| Error recording | Records error status and diagnostic attributes or events | Grouping failures; check the SDK’s exception handling before export |
| Client span naming mode | Selects a published naming set where configurable | Matching dashboards to the names emitted by the client |
| Client metrics | Appended events, batch appends, retrievals, append durations, constraint violations and append errors | Client-side append rates, latency and store usage |
| Client observer lag reporting | Opt-in periodic lag measurements for a namespace and sequence where supported | Monitoring the client’s observers without scraping their state on demand |
| Trace propagation to the kernel | A propagating client sends the active W3C trace context to the kernel | Joining application and kernel spans in one trace |
| Client diagnostics logger | Routes client lifecycle and observer diagnostics into the host's logging | Seeing connection and observer problems in application logs |

### Event source ids in telemetry

An event source id is often a customer, account or person key. Choose per process:

| Mode | Effect | Use when |
| --- | --- | --- |
| `Omitted` | No id on spans | Default choice for anything personal; no key needed |
| `Hashed` | A keyed pseudonym | Correlating an ID across spans when producers use a compatible hash format and the same secret key |
| `Raw` | The id unchanged | Only where the tracing backend may hold that data, such as local development |

The kernel hashes with a random per-process key unless configured, so its default is stable only for one process lifetime. For client defaults and matching hashes, see Event source ids in your language reference. Rotating a key breaks correlation across the rotation. The policy governs the event source attribute, not other attributes, exception details, logs or native telemetry metadata.

### Chronicle kernel

| Capability | What it does | Use when |
| --- | --- | --- |
| OTLP export per signal | Traces, metrics and logs exported only for signals with a configured endpoint | Always set on the kernel deployment |
| Kernel spans | Append, append-many, observer delivery and reactor or reducer registration spans, plus unary gRPC and HTTP requests; streaming calls, keep-alives and health checks are excluded | Following an append into the kernel and timing deliveries |
| Orleans tracing | Opt-in export of Orleans runtime and grain-call spans; context still propagates when off | Diagnosing grain calls; off otherwise for volume |
| Outbound gRPC tracing | Opt-in spans for the kernel's own gRPC calls | Diagnosing kernel-to-client calls; check it first when span volume is high |
| Metric naming mode | `Legacy` (default), `Convention` or `Both` for kernel metric names, units and keys | Moving to `cratis.chronicle.*` names; `Both` only during migration |
| Metric series limit | Series per instrument (default 500, or 1000 with MongoDB command metrics) | Many active observers overflow the limit |
| Observer failure counters | Failed attempts, quarantined partitions, quarantined observers | Alerting on stuck read models and reactors |
| Observer and job state gauges | Failing and quarantined partitions now, abnormal state, lag distance, stalled, resident and dormant observers, running jobs and job progress | Dashboards of current health rather than event counts |
| Kernel append duration | Records append latency as a histogram | Separating kernel latency from request or client latency |
| Delivery suspicion counters | Suspected skipped events, failed dispatches and spills to catch-up | Investigating possible missed deliveries |
| Alert incident metrics | Open alert incident gauges; on by default, switchable per silo | Alerting on open incidents; turn off only when the backend cannot afford them |
| Observer failure logs | Warning for the first failure of a partition episode; repeats and exception details at Debug | Reading failures in logs; enable Debug for the observer category only, briefly |
| Federation producer metrics | Delivered events and bytes, throttled and denied pulls, protected events skipped | Diagnose throughput, refusals and protection on a producer link |
| Federation consumer metrics | Pulled, appended and skipped events, errors and lag | Diagnose inbox delivery and catch-up on a consumer binding |

### Stage and diagnostic tools

| Capability | What it does | Use when |
| --- | --- | --- |
| Stage extension log forwarding | `Log` routes records to `Cratis.Stage.Extensions.<System>` with system, tenant, invocation, attempt, origin, causation and `attr.<key>` scope fields | Debugging an extension without a separate log pipeline; filter sensitive messages and attributes at the producer |
| Stage extension metric forwarding | `RecordMetrics` records counters and histograms on the `Cratis.Stage.Extensions` meter as `stage.extension.<name>`, tagged with `stage.extension.system`, `stage.tenant` and supplied attributes; up to 64 distinct instruments per system | Monitoring extension work with Stage’s metric export |
| Stage extension trace context | Stage’s `extension.invoke` span on `Cratis.Stage.Extensions` supplies `RequestContext.traceparent`; the extension exports its own child spans | Tracing invocation latency across Stage and an extension |
| CLI health snapshot | `cratis chronicle diagnose` reports scoped observer health, failed partitions, recommendations and the event log tail; incomplete checks are not healthy | Checking live state rather than relying on sampled telemetry; see `cratis-cli-terminal-workbench` |
| CLI health watch | `--watch` refreshes the table until stopped; `--interval` adjusts its cadence | Watching a recovery; use a one-shot check for automation |
| CLI scope aggregation | `--all-namespaces` checks the selected store’s namespaces; `--all-event-stores` checks every discovered store and namespace | Checking a deployment rather than a single scope |
| CLI required observers | Repeat `--require-observer` for exact IDs with explicit `--event-store` and `--namespace`; do not combine with scope aggregation | Failing a scheduled check when an expected observer is missing or not running |
| Prologue OTLP capture | Prologue’s OpenTelemetry source captures signal metadata via an OTLP proxy with service filtering, attribute-value allowlisting and optional upstream forwarding; drops captured log bodies and metric values | Gathering evidence for a Screenplay, not routine alerting; protect captures and see `cratis-modeling-trace-existing-behavior` |

## Never record

Keep these out of span attributes, metric dimensions, baggage, resource attributes and log fields, because exported telemetry outlives access control on the source data:

- Command, event, query or read model payloads, including personal data and values marked `NotAudited` where that annotation is used. Audit exclusions do not redact telemetry.
- Identity values, claims, tokens, headers or cookies.
- Exception messages or stacks from foreign code; record the error type. If the SDK records details, sanitize or drop them before they reach the backend.
- Concrete URLs; record the route template.
- Database statement text that contains values; record the operation or the parameterized statement.
- Tenant as a resource attribute or baggage entry; use a span attribute when tenant context is needed.
- Per-request, per-event, stream, partition and event source identifiers as metric dimensions. Bounded artifact identifiers such as registered observer IDs can identify the component being measured.

Redact structured log values before formatting the message: an interpolated value cannot be removed later.

## Naming application-authored signals

Published names are a contract that dashboards and alerts depend on, so expose them as constants.

- Scope: `<Owner>.<Product>[.<Part>]` in the product's casing.
- Spans: `<owner>.<product>.<entity>.<operation>`, lowercase and low-cardinality. Type names go in attributes, never in the span name.
- Attributes: OpenTelemetry semantic conventions first (`error.type`, `http.*`, `rpc.*`, `db.*`), then `<owner>.<product>.<concept>.<attribute>`, with lowercase enumerated values.
- Metrics: `<owner>.<product>.<entity>.<measure>` with a UCUM unit and a description, no unit or `_total` in the name. Use seconds (`s`) for duration histograms.
- The `cratis.` prefix and `Cratis.` scopes belong to the platform; use the application's own.
- Choose one published name per measurement in a dashboard or alert; never sum equivalent series under different names.

## When something is missing

Follow [troubleshooting](references/troubleshooting.md) in order: provider or handler, scope, sampling, endpoint, then the backend. Separate root spans are not a connected trace; compare with what your SDK supports. Stop and report if telemetry exposes protected data.
