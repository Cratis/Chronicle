---
name: cratis-fundamentals-telemetry
description: Use when a .NET service declares its own counters, gauges, histograms or trace spans with Cratis Fundamentals, registers and subscribes them for export, or a declared instrument never reaches the collector; or when Go code attaches, reads or propagates a correlation ID on a `context.Context` with the Fundamentals `correlation` package (`WithID`, `FromContext`) in its own `net/http` middleware, worker or job outside an Arc request. Not for Arc or Chronicle built-in signals, cross-service tracing, sampling strategy or alerting (use cratis-observability).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Typed metrics and spans

## Contents

- What it is
- When to use it
- How it behaves at runtime
- Default path
- Capability catalog
- Pitfalls
- Verify the emitted signals

## What it is

Cratis Fundamentals turns instrumentation into declarations. Declare one method per instrument (a counter, gauge, histogram or span) with its name, description and unit; its parameters are the measurement and the tags. A compile-time generator writes the body: it creates the instrument once per meter, assembles the tags, and records the value or starts the span. Call sites then read like domain verbs on a typed meter or activity source that belongs to one owner class.

The signals are standard OpenTelemetry-compatible meters and activity sources, so ordinary listeners, exporters and collectors see them. Nothing leaves the process until a telemetry provider subscribes the instrument's scope name and an exporter is configured. A separate Cratis host setup does both in one call.

This capability is C#-only. Other SDKs create application instruments with the language's OpenTelemetry API; their references say what to use. The Go reference also covers the Fundamentals correlation ID carried on the request context; correlation in general belongs to `cratis-observability`. Python has no Cratis application SDK: use OpenTelemetry's Python API directly in that process.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Names in this skill and its references (`Contoso.Reporting`, a report worker and its `contoso.reporting.*` instruments) are illustrative.

## When to use it

| Need | Instrument |
| --- | --- |
| A count that only grows: completed reports, failures by outcome | Counter |
| The current level of something: queue depth, pending reports | Gauge |
| The distribution of a size or duration: build time, payload size | Histogram; durations in seconds with unit `s` |
| One operation's timing, nesting and context across calls and services | Span |

Telemetry is operational and lossy: sampling, aggregation and cardinality limits drop detail. Record business facts that must survive as events, and per-request detail as span attributes or logs, never as metric tags. For the signals Arc and Chronicle already emit, configure export instead of instrumenting again (`cratis-observability`).

## How it behaves at runtime

- **Owner type.** Each typed meter or activity source is bound to an owner type, the class that records. By default its scope name is the owner's full type name (for example `Contoso.Reporting.ReportWorker`), or its short name when the type has no full name, with one singleton per owner. A named registration instead shares one scope name, optionally versioned, among the consumers that request it by key.
- **Instruments.** A generated metric method creates its instrument on first call, once per underlying meter, then records. Name, description and unit come from the declaration. The description is help text and never part of the exported name.
- **Measurement and tags.** After the meter argument, the first parameter whose type is written as the built-in name of the instrument's numeric type is the measurement. The match compares spellings, so an alias for the same type does not match (see Declaring instruments in your language reference). A counter without a measurement adds one per call. Every other parameter is a tag; an explicit tag key never changes which parameter is the measurement. Metric tag keys are the parameter name as written; span tag keys are the parameter name in snake_case (`reportId` becomes `report_id`). An explicit tag key replaces either form.
- **Meter scopes.** A meter scope pairs a meter with shared tags. It affects only calls that receive the scope as their first argument. It is not ambient, and disposing it changes nothing already recorded.
- **Spans.** A generated span method starts an activity with the declared name and kind (internal unless declared), sets one tag per parameter and returns a scope. The ambient current span becomes the parent, so nested spans form a tree without passing parents around. Disposing the scope stops the span. A span that is never stopped is never exported, and later spans in the same flow nest under it.
- **Failures.** The generated span sets no status and records no exception. On failure, mark the scope's underlying activity yourself (see Recording in your language reference).
- **Presence, recording and export.** With no listener, a metric call emits nothing, but it still evaluates its arguments, builds its tags and looks up its instrument, so keep costly tag values out of hot paths. A span call then returns a scope without an activity. A sampler that drops a span can still create its activity, which is then neither recorded nor exported. Code that touches the underlying activity must tolerate its absence and check that it is recording before costly attribute work.
- **Subscription is by scope name.** The Cratis host setup subscribes `Cratis.*` only. An application owner's type name does not match it, so add that scope to the meter and trace subscriptions explicitly. Registering a meter or source for dependency injection never subscribes it.
- **Export is opt-in.** An OTLP exporter exists only for a signal with a configured endpoint (see Configuration below).

## Default path

1. **Choose and name the instrument.** Pick the instrument from the table above. Name it in the application's own namespace, `<app>.<area>.<entity>.<measure>`, lowercase, with a unit and a description; durations are histograms in seconds. The `cratis.` prefix and `Cratis.` scopes belong to Cratis products. Published instrument names and tag keys are a contract with dashboards and alerts, so renaming one is a breaking change.
2. **Declare beside the owner.** Put one owner's declarations in one declaration container next to that class (see Declaring instruments in your language reference). Reference the generator directly in that project (see Packages in your language reference); it does not arrive through Arc or Chronicle. Keep tags to bounded categories such as an outcome or a format, because every distinct combination becomes a separate series. Never tag with identifiers, credentials or personal data.
3. **Make the typed meter and source resolvable.** Arc's host setup registers them for every owner type. In a host without Arc, use the Fundamentals convention bindings (`cratis-fundamentals-type-discovery`). A generated method registers nothing by itself.
4. **Record.** Inject the owner's typed meter and activity source and call the generated methods. Hold every span scope in the language's scoped-disposal construct, so the span stops even when the operation throws.
5. **Subscribe.** Call the Cratis host setup once and add the owner's full type name to its meter and trace subscriptions.
6. **Prove it locally.** Build with warnings as errors. Then run one code path against an in-memory listener (see Verify in a listener in your language reference) and observe the counter increment, the histogram unit and the completed span under its parent.
7. **Export only when a collector should receive the signals.** Configure it through `OTEL_*` settings (see Configuration in your language reference) and repeat the check at the collector. Keep endpoints and exporter headers out of code, because headers carry credentials and endpoints differ per environment.

Done when each signal arrives at the local listener, and at the collector when export is configured, with the expected scope, name, unit and tag keys. A successful build proves only the declaration.

Choose a **named meter or activity source** instead when several owner types must publish under one product scope or the scope must carry a version. Choose a **meter scope** when several calls share the same tags.

## Capability catalog

Each entry names a capability. Your language reference documents its API under the same heading.

### Declaring instruments

- **Generator**: the compile-time package that writes the method bodies and the span-disposal check. Every project that declares instruments references it directly.
- **Declaration container**: a static partial class directly inside a namespace, holding static partial instrument methods whose bodies the generator supplies. Use it for every declaration.
- **Counter**: a monotonic sum with name, description, optional unit and numeric type. The measurement is optional; without one, each call adds one.
- **Gauge**: records the current value for each tag set. The measurement is required. Use it for levels that rise and fall.
- **Histogram**: records a distribution. The measurement is required. Durations use unit `s` and values in seconds.
- **Span**: a name and an optional kind. Use internal for in-process work, server to handle an inbound request, client for an outbound call, producer to send a message and consumer to receive one. The method returns an activity scope.
- **First parameter**: a typed meter when the call uses method tags only, or a meter scope to add that scope's tags. For spans, a typed activity source.
- **Measurement parameter**: the first parameter after the meter whose type is written as the built-in name of the instrument's numeric type, in any position. An explicit tag key on it does not make it a tag.
- **Tag parameters**: every remaining parameter. Metric keys are the parameter name as written; span keys are snake_case.
- **Explicit tag key**: a per-parameter marker that emits the given key verbatim. Use it for dotted keys and for keys that dashboards already depend on, so renaming a parameter cannot change them.

### Runtime types

- **Typed meter**: the meter for one owner type, exposing the underlying platform meter.
- **Meter scope**: begun from a typed meter with tags given as a dictionary, or as an object whose property names become the keys.
- **Typed activity source**: the activity source for one owner type, exposing the underlying platform source.
- **Activity scope**: returned by a span method. It exposes the underlying activity for status, extra attributes or events. The activity is absent when nothing listens, and can be present but not recording when the sampler drops the span. Disposing the scope stops the span.
- **Wrapping an existing meter or source**: build a typed meter or source over a supplied platform meter or source. Use it in specs that listen to a private meter, or to share one deliberately.
- **Other instrument kinds**: up-down counters and observable (callback) instruments cannot be declared. Create them once, in a long-lived service, on the typed meter's underlying platform meter.

### Registration

- **Convention bindings**: register per-owner typed meters and sources as singletons for every owner type, without replacing existing registrations. Arc's host setup includes them.
- **Named meter**: registers one shared platform meter under a name, plus keyed typed meters that use it. The instrumentation-scope version is optional. The first registration of a name wins, and a blank name is rejected.
- **Named activity source**: the same for traces.
- **Keyed resolution**: a consumer requests the typed meter or source by the registered name and receives the shared one, whatever its owner type. The shared platform meter or source resolves by the same name, for instruments the generator cannot declare. Named registration adds keyed services only, so unkeyed consumers keep per-owner scopes.

### Host telemetry setup

- **One-call host setup**: configures the resource, logs, traces and metrics with Cratis defaults on the host application builder. This is the default.
- **Compose into an existing OpenTelemetry builder**: for a host that already starts OpenTelemetry. It reads the application's configuration from dependency injection, or takes a separate telemetry configuration. Use it instead of the one-call setup, never alongside it. A service identity the host already sets on the resource is kept.
- **Cratis-only subscription**: adds `Cratis.*` to the trace and metric providers without a resource, exporter or host instrumentation. Use it when the application owns its whole pipeline.
- **Trace and metric callbacks**: add application scopes, extra instrumentation or a replacement health-path filter. They run before the service provider is built.
- **Service name and version**: resource fallbacks, used only when neither configuration nor the host's own resource setup names the service. The name defaults to the lowercase entry assembly name and the version to its informational version.
- **Exception details**: off by default. Exported logs then lose the `exception.message` and `exception.stacktrace` attributes, and a log carrying an exception loses the exception and its formatted message but keeps `exception.type`. The message template, other attribute values and scopes export as logged, so redact secrets and personal data before logging. Turn details on only after a privacy review.
- **Metric views**: off by default. When on, Cratis owns metric shaping through one view and applies the next three settings. Do not register another view for the same instruments, because each matching view creates its own stream. Settings are captured at registration, so later changes have no effect.
- **Cardinality limit**: the number of distinct tag sets per metric stream, 2000 unless changed. Excess tag sets fold into one point tagged `otel.metric.overflow=true`.
- **Seconds histogram boundaries**: buckets for histograms from `Cratis.*` meters with unit `s` and no instrument advice. Clear them to keep advice or the SDK defaults. Application meters do not match, so shape them with a metric policy.
- **Metric policy**: per exact instrument name, case-insensitive. It sets the allowed tag keys (an empty list removes all), histogram boundaries and a cardinality limit. An invalid limit, boundary list or key fails at registration, even while views are off.
- **Default instrumentation**: logs with scopes and formatted messages; `Cratis.*` sources and meters; inbound HTTP traces (skipping `/health`, `/healthz`, `/ready`, `/readyz` and `/readiness`) and outgoing HTTP traces; inbound HTTP, outgoing HTTP and runtime metrics; one OTLP exporter for each signal that has an endpoint.

### Build-time diagnostics

- **Undisposed span scope**: a warning when a span scope is discarded or assigned outside a scoped-disposal construct.
- **Declaration errors**: a metric method without a first parameter, with a first parameter that is not a typed meter or meter scope, or a gauge or histogram without a measurement; a span method without a typed activity source first or not returning an activity scope.

### Configuration

Each key is read from the environment first, then from the application's configuration. Where a key has a per-signal form (traces, metrics, logs), the per-signal value wins over the shared one.

- **Service identity** (`OTEL_SERVICE_NAME`, `OTEL_RESOURCE_ATTRIBUTES`): the service name and extra resource attributes per deployment. They override the code fallbacks.
- **Endpoint** (shared or per signal): turns export on for the signals it covers. Set only the trace endpoint for trace-only export. An address that is not absolute `http` or `https` fails startup.
- **Protocol** (shared or per signal): gRPC unless `http/protobuf`; match the collector's listener. Over HTTP, the shared endpoint gains the per-signal path and a per-signal endpoint is used as given.
- **Headers** (shared or per signal): exporter credentials. Supply them through the deployment's secret mechanism.
- **Timeout and compression** (shared or per signal): a positive export timeout in milliseconds, and `gzip` or `none`. Other values are ignored.
- **Exporter selection** (per signal): when set, that signal exports only if the list contains `otlp`. Use `none` to stop one signal's export and keep the others.
- **Sampler and argument**: always on, always off or a trace-id ratio from 0 to 1, each optionally parent-based. It wins over a sampler set in the trace callback; an invalid ratio fails startup.
- **Propagators**: trace context, baggage (both by default) or `none`. When set, they replace the OpenTelemetry propagator and limit what inbound HTTP requests extract, unless the application registered its own inbound propagator. `none` does not stop outgoing HTTP calls from carrying trace context (see Configuration in your language reference).
- **Disablement** (`OTEL_SDK_DISABLED`): `true` turns off traces, metrics and logs. Use it for runs that need no telemetry.
- **Metric reader timing**: the export interval and timeout in milliseconds, used only when metrics export. The interval must be positive; the timeout can be zero.
- **Log batching**: queue size, batch size, schedule delay and export timeout, positive values only. The batch size never exceeds the queue size.

## Pitfalls

- **Scope never subscribed.** This is the most common reason a working declaration exports nothing. Compare the actual scope name (the owner's full type name or the registered name) with the provider's subscriptions.
- **No generated bodies.** The generator is missing from the declaring project, or the container is not a top-level static partial class in a namespace. Check the build output before suspecting export.
- **Two pipelines.** Calling both the one-call setup and the compose form, or adding another OTLP exporter beside them, duplicates every signal.
- **Unbounded tags.** Identifiers for users, tenants, requests or entities multiply series until the cardinality limit folds them into overflow. Put per-request context on spans or in logs.
- **Wrong instrument.** A gauge reports only the last value per tag set, and a counter only grows. Choose by what a dashboard must show.
- **Wrong unit.** Milliseconds in a seconds histogram, or a unit inside the name, makes dashboards misread both.
- **Measurement type mismatch.** A parameter type written as an alias rather than the built-in name is not the measurement: the value silently becomes a tag and a counter adds one instead. A gauge or histogram fails to build.
- **Renaming published signals.** Names and tag keys are a contract with dashboards and alerts. To replace one, publish both names for a deprecation period, never sum the old and new series, and follow the rename procedure in `cratis-observability`. Explicit tag keys keep keys stable when parameters are renamed.

## Verify the emitted signals

- Inspect the generated implementations for the expected measurement, tags and instrument name. Never edit generated files, because the next build overwrites them.
- Confirm that every span stops and nests under the expected parent.
- For Prometheus, the description becomes HELP text. Exporters may append the unit to the exported name, so keep units out of instrument names and check the exported name before updating dashboards.
- When nothing arrives, check in this order: the scope subscription, `OTEL_SDK_DISABLED`, the sampler, the endpoint and exporter selection, and only then the collector.
