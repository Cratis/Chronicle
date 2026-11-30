<!-- cratis-ai-managed: skills/cratis-observability/references/csharp.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Observability across the Cratis stack

Wire telemetry once, prove spans and metrics reach a backend, and keep sensitive values out of them. Apply the Cratis OpenTelemetry convention for names and values that must never be recorded; do not restate it in code comments.

Sibling skills own adjacent ground:

- For application-owned instruments, use `cratis-fundamentals-telemetry` to declare generated metrics and spans (`[Counter]`, `[Span]`) and subscribe application meters. If the skill is missing, install the `cratis/fundamentals` profile.
- For kernel storage, TLS and other deployment settings, use the `cratis-chronicle-deploy-kernel` skill (in `cratis/chronicle/core`).

## Setup (.NET)

The single entry point is `AddCratisOpenTelemetry` from the `Cratis.OpenTelemetry` package (Fundamentals; a separate package from `Cratis.Fundamentals`). Do not hand-roll `AddSource` lists for Cratis scopes.

```csharp
using Cratis.OpenTelemetry;

builder.AddCratisOpenTelemetry();
```

`builder` is the host's `IHostApplicationBuilder` (a `WebApplicationBuilder` or a worker host builder). Call it once, before building the host.

It registers the `Cratis.*` activity sources and meters (so Arc, the Chronicle client and kernel scopes are all covered), ASP.NET Core, HttpClient and runtime instrumentation, scoped and formatted logs, and its own OTLP exporter per signal. It brings its own exporter: **do not also call `UseOtlpExporter()` or `AddOtlpExporter()`**, or the host exports twice.

Alternatives, chosen only by condition:

| Condition | Use |
| --- | --- |
| The host already calls `AddOpenTelemetry()` | `services.AddOpenTelemetry().WithCratis(configuration)` (do not also call `AddCratisOpenTelemetry`) |
| The application owns the whole provider pipeline | `AddCratisInstrumentation()` on `TracerProviderBuilder` and `MeterProviderBuilder`: it only subscribes `Cratis.*` |
| Extra sources such as gRPC client, MongoDB or Orleans | `ConfigureTracing` / `ConfigureMetrics` on the options |

Read `references/dotnet-setup-and-options.md` when you need the option table, environment keys, resource identity, metric views or cardinality limits.

### Configure through `OTEL_*` only

- Export is opt-in: with no OTLP endpoint configured there is no OTLP exporter. Set `OTEL_EXPORTER_OTLP_ENDPOINT` (or a per-signal endpoint) in the deployment environment.
- `OTEL_SERVICE_NAME` wins. `options.ServiceName` is only the fallback when it is unset; never hard-code the service name.
- Sampling: set `OTEL_TRACES_SAMPLER` (for example `parentbased_traceidratio`) with `OTEL_TRACES_SAMPLER_ARG`, and justify a changed rate with a measured span rate. A parent-based sampler inherits the upstream decision, so an unsampled caller hides downstream spans.
- `OTEL_SDK_DISABLED=true` turns the providers off.
- Exporter headers are secrets: take them from the deployment's secret store, never from code or committed configuration.

## What you get

| Scope (source and meter) | Emits |
| --- | --- |
| `Cratis.Arc` | Command and query spans and metrics (`cratis.arc.command.execute`, `cratis.arc.query.perform`, `cratis.arc.command.duration`) |
| `Cratis.Arc.MongoDB` | MongoDB meter |
| `Cratis.Chronicle.Client` | Client spans for append, unit of work, reactor and reducer handling |
| `Cratis.Chronicle` | Kernel spans and meters |

Use the emitted span, attribute and metric names in [Arc and Chronicle signals](arc-and-chronicle-signals.md) when checking dashboards.

## Trace boundaries

- A command reaching the Chronicle client and its append calls are one trace; the client propagates trace context over gRPC.
- Observer, reactor and reducer processing is **not** guaranteed to sit under the command's trace. Do not expect observer spans inside the trace of the command that caused them.
- Correlation is partial. Arc spans and the unit-of-work commit and rollback client spans carry the correlation id (`cratis.correlation_id` on Arc, `correlation_id` on the unit of work). Append, reactor and reducer spans carry none, and observer spans cannot be joined to the command by id: find them by observer id, store, namespace and sequence. The only baggage key is `cratis.correlation_id`. Exact attributes are in `references/arc-and-chronicle-signals.md`.

## Never record

The rule lists the contract. The practical traps:

- Event source ids: the .NET client's `EventSourceIdTracing` defaults to `Raw`, so ids reach the backend unchanged. Choose `Hashed` (needs `Telemetry:EventSourceIdHashKey` of at least 32 characters from a secret store) or `Omitted` unless the id is known to be non-personal. The kernel also defaults to `Raw`. Set client and kernel separately, with the same key to correlate. These options do not redact logs.
- Failed append and handle spans carry `error.type`, not exception messages. Do the same in your own spans; `IncludeExceptionDetails` is off by default, keep it off in production.
- No command, event, query or read model payloads, tokens or identity values in span attributes, metric tags, baggage or resource attributes. Tenant is never a resource attribute or baggage.
- Metric tags are bounded categories, never ids.

## Verify

Run the app against a local viewer; do not claim telemetry works from a clean build.

1. Start the Aspire dashboard container (image `mcr.microsoft.com/dotnet/aspire-dashboard`, UI on 18888, OTLP/gRPC published as 4317). Anonymous access is local-only. See `references/chronicle-kernel-export.md` (Local viewer).
2. Start the app with `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317` and open `http://localhost:18888`.
3. Issue one command that appends an event. Pass when the **Traces** view shows your service name, a `cratis.arc.command.execute` span and a client append span (`client.event_sequence.append`, or `cratis.chronicle.client.event_sequence.append` in convention mode) in one trace.
4. Pass when a reactor span (`client.reactor.handle`; a reducer emits `client.reducer.handle`) appears as its own trace, not nested under the command.
5. Pass when the same run with `OTEL_EXPORTER_OTLP_ENDPOINT` unset exports nothing and nothing fails.
6. Stop the dashboard container when done.

## Pitfalls

- A source missing from the tracer provider drops its spans silently with no warning.
- Calling both `AddCratisOpenTelemetry` and `UseOtlpExporter()` duplicates every signal.
- A hard-coded service name hides a wrong deployment identity; supply it through `OTEL_SERVICE_NAME`, with `options.ServiceName` only as the fallback.
- Unbounded metric tags create series until the SDK folds the rest into one `otel.metric.overflow=true` series. Arc separately caps 1,000 distinct command or query names and records the rest as `_other`. These are different limits.
- Rejections (validation, authorization) do not fail a command span; read the outcome attribute.
- The Chronicle kernel's own setup (`AddChronicleTelemetry`) exports only when an endpoint is set and always reports `service.name` as `Chronicle` (`OTEL_SERVICE_NAME` does not change it); the kernel is configured separately from the application.

## Keep source identity out of exported diagnostics

The Chronicle client defaults `EventSourceIdTracing` to `Raw`. It does not automatically redact the event source ID. When no correlation by source is needed, set `options.EventSourceIdTracing = EventSourceIdTracing.Omitted` on the Chronicle telemetry options. If stable pseudonyms are needed, select `Hashed` and supply `EventSourceIdHashKey` from a secret store (at least 32 characters). Check kernel and exporter configuration separately.

Trace a disposable write with a recognizable synthetic ID and inspect the exported span, not just the configured option. Verify that omission emits no source ID or hashing emits no raw ID. Never put even a hashed per-source value into a metric label: hashing does not bound cardinality. Redact structured inputs before formatting a message. Avoid payloads, credentials, raw identities and third-party exception text in logs, spans and metrics; a span policy cannot sanitize a string you already formatted.
