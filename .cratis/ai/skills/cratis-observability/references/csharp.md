<!-- cratis-ai-managed: skills/cratis-observability/references/csharp.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Observability in C#

## Contents

- What C# gives you
- Set up export
- Other setups
- Application-owned scopes
- Arc signals
- Correlation ids
- Chronicle client spans
- Event source ids
- Trace propagation
- Client logs
- Verify the result
- Gotchas
- Not supported in this SDK

Names such as `orders-api`, `RegisterOrder` and `Contoso.Orders` are illustrative.

## What C# gives you

Arc, its MongoDB integration and the Chronicle .NET client publish `System.Diagnostics` activity sources and meters. They emit only after an OpenTelemetry provider subscribes the scope; Arc has no switch of its own.

| Scope | Kind | Emits |
| --- | --- | --- |
| `Cratis.Arc` | Source and meter | Command, validator, query, push, filter, identity and controller-action spans; command and query durations, command outcomes, observable query subscriptions and pushes; hyphenated MongoDB instruments (`mongodb-*`) |
| `Cratis.Arc.MongoDB` | Meter | Dotted MongoDB connection and command instruments |
| `Cratis.Arc.ReadProtection` | Meter | `cratis.arc.read_protection.events` |
| `Cratis.Chronicle.Client` | Source | Append, append-many, unit-of-work commit and rollback, reactor and reducer handle spans |

All match `Cratis.*`. Names and attributes are in [Arc and Chronicle signals](csharp-arc-and-chronicle-signals.md); the kernel is configured in its deployment (`chronicle-kernel-export.md`).

## Set up export

Add the `Cratis.OpenTelemetry` package to the host project (it is separate from `Cratis.Fundamentals`), then call it once before building the host:

```csharp
using Cratis.OpenTelemetry;
using Microsoft.AspNetCore.Builder;

var builder = WebApplication.CreateBuilder(args);
builder.AddCratisOpenTelemetry();
builder.AddCratis();

var app = builder.Build();
app.UseCratis();
await app.RunAsync();
```

Configure identity and export in the deployment, never in code:

```bash
OTEL_SERVICE_NAME=orders-api
OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317
```

What the call registers:

- `Cratis.*` sources and meters, ASP.NET Core tracing (health and readiness paths skipped) and metrics, `HttpClient` tracing and metrics, runtime metrics.
- OpenTelemetry logging with scopes and formatted messages, exception details reduced to `exception.type`.
- Resource, sampler and propagators from `OTEL_*`, and one OTLP exporter per signal that has an endpoint. Without an endpoint nothing is exported and nothing fails.

It works on any `IHostApplicationBuilder`, so a worker host uses the same call. Every option, key, sampler, metric view and the health-filter override are in [OpenTelemetry setup options](csharp-setup-options.md).

## Other setups

| Condition | Use instead |
| --- | --- |
| The host already calls `services.AddOpenTelemetry()` and registers no exporter | `services.AddOpenTelemetry().WithCratis()`: the same registrations on the existing builder |
| The host already owns resource, logging and exporters, for example a service-defaults project calling `UseOtlpExporter()` | `tracing.AddCratisInstrumentation()` and `metrics.AddCratisInstrumentation()`: subscriptions only |
| The host cannot reference `Cratis.OpenTelemetry` | Subscribe the scopes by name, as below |

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource("Cratis.*").AddOtlpExporter())
    .WithMetrics(metrics => metrics.AddMeter("Cratis.*").AddOtlpExporter());
```

`Cratis.Chronicle.AspNetCore` also offers `AddCratisChronicleInstrumentation()` (namespace `Cratis.Chronicle.AspNetCore.OpenTelemetry`) for the client source alone; the wildcard already covers it.

## Application-owned scopes

`Cratis.*` does not match the application's own scopes, and an unsubscribed scope exports nothing without warning. Add them through the callbacks:

```csharp
builder.AddCratisOpenTelemetry(options =>
{
    options.ConfigureTracing = tracing => tracing.AddSource("Contoso.Orders");
    options.ConfigureMetrics = metrics => metrics.AddMeter("Contoso.Orders");
});
```

An unkeyed `IActivitySource<T>` or `IMeter<T>` is named after the type's full name: subscribe that name or register a named source (`cratis-fundamentals-telemetry`). Optional instrumentation packages (gRPC client, MongoDB driver) are referenced by the host and added in the same callbacks.

## Arc signals

Publish nothing by hand: subscribing is enough. Use the constants (namespace `Cratis.Arc`) in alert code and specs instead of strings:

| Class | Holds |
| --- | --- |
| `WellKnownDiagnostics` | `ActivitySourceName`, `MeterName` |
| `WellKnownTelemetryNames` | Every span, attribute, span event and metric name, `Other` (`_other`) and transport values (`SnapshotTransport`, `ObservableTransport`, `WebSocketTransport`, `ServerSentEventsTransport`, `UnknownTransport`) |
| `WellKnownOperationOutcomes` | `Success`, `Validation`, `Authorization`, `AppendRejected`, `Cancelled`, `Error` |
| `WellKnownMongoDBDiagnostics` (namespace `Cratis.Arc.MongoDB`) | `MeterName` |

Assert a span in a spec without a backend:

```csharp
using System.Diagnostics;
using Cratis.Arc;

var spans = new List<Activity>();
using var listener = new ActivityListener
{
    ShouldListenTo = source => source.Name == WellKnownDiagnostics.ActivitySourceName,
    Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
    ActivityStopped = spans.Add
};
ActivitySource.AddActivityListener(listener);

// Execute RegisterOrder, then:
var execute = spans.Single(span => span.OperationName == WellKnownTelemetryNames.CommandExecuteSpan);
var outcome = execute.GetTagItem(WellKnownTelemetryNames.CommandOutcome);
```

Expect `WellKnownOperationOutcomes.Success`; a rejected command shows `Validation`, `Authorization` or `AppendRejected` with status unset, and only `Error` sets Error status. Command spans also carry `cratis.arc.command.type` (full type name), `cratis.correlation_id`, and `cratis.tenant`/`cratis.tenant.id` when tenancy is resolved.

## Correlation ids

- Arc reads the `X-Correlation-ID` header. Rename it only to match a gateway: `Cratis:Arc:CorrelationId:HttpHeader`, or `options.CorrelationId.HttpHeader` in `AddCratisArc`/`AddCratis(configureArcOptions:)`.
- A non-empty GUID is reused; anything else is replaced by the current or a new id. The value is echoed in the response header and returned in the command result.
- The Chronicle client reads the same current correlation id when appending, so stored events carry it.
- Spans: `cratis.correlation_id` on Arc operation spans; `correlation_id` (plus `cratis.correlation_id` in Convention mode) on unit-of-work spans only.

## Chronicle client spans

Configure through the Chronicle builder; with Arc use `AddCratis(configureChronicleBuilder: ...)` or `WithChronicle(configureChronicleBuilder: ...)`:

```csharp
using Cratis.Chronicle;

builder.AddCratis(configureChronicleBuilder: chronicle => chronicle.WithTelemetry(telemetry =>
    telemetry.SpanNames = ClientSpanNames.Convention));
```

| `SpanNames` | Span names | Attributes |
| --- | --- | --- |
| `Legacy` (default) | `client.event_sequence.append`, `client.reactor.handle`, ... | Legacy keys only: `event_store_name`, `namespace_name`, `event_sequence_id`, `event_source_type`, `event_source_id`, `reactor_id`, `reducer_id`, `correlation_id` |
| `Convention` | `cratis.chronicle.client.*` (constants on `WellKnownClientSpanNames`, namespace `Cratis.Chronicle.Diagnostics`) | Legacy keys plus `cratis.event_store.name`, `cratis.event_store.namespace`, `cratis.event_sequence.id`, `cratis.event_source.type`, `cratis.event_source.id`, `cratis.observer.id`, `cratis.observer.type`, `cratis.correlation_id` (constants on `WellKnownTelemetryAttributes`) |

The callback receives `ChronicleTelemetryOptions`, the same object as `ChronicleOptions.Telemetry`. Choose `Convention` for new dashboards; it keeps the `Legacy` keys too, so existing queries keep matching. Configuration alternative: `Cratis:Chronicle:Telemetry:SpanNames`.

- Append spans carry `cratis.chronicle.append.outcome`: `success`, `error`, `concurrency_violation` or `constraint_violation`.
- Failures set Error status and `error.type` (exception type or a short code), never a message. Reactor and reducer spans cover one delivery.

## Event source ids

The .NET client defaults to `Raw`. Choose before the first export when ids can identify a person:

```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Diagnostics;

var hashKey = builder.Configuration["OrdersSecrets:EventSourceIdHashKey"];
builder.AddCratis(configureChronicleBuilder: chronicle => chronicle.WithTelemetry(telemetry =>
{
    telemetry.EventSourceIdTracing = EventSourceIdTracing.Hashed;
    telemetry.EventSourceIdHashKey = hashKey;
}));
```

- `Omitted` needs no key. `Hashed` needs a key of at least 32 characters from the secret store, or the client fails validation; hashes are 32 lowercase hex characters and match the kernel's only with the same key.
- Configuration alternative: `Cratis:Chronicle:Telemetry:EventSourceIdTracing` and `...:EventSourceIdHashKey`. Set each value in one place.
- The mode governs spans only, not logs or stored events. Set the kernel separately (`chronicle-kernel-export.md`).

## Trace propagation

The client's gRPC channel uses the default .NET HTTP handler, which injects the active W3C trace context into every call. Unary calls such as appends therefore join the command's trace in the kernel once the kernel exports traces. Observer deliveries arrive over long-lived streams, so reactor and reducer spans start their own traces. Nothing to configure.

## Client logs

Hosted clients (`AddCratisChronicle`, `AddCratis`, `WithChronicle`) log through the host's `ILoggerFactory`, so connection and observer diagnostics reach OpenTelemetry logs. A `ChronicleClient` constructed by hand logs nowhere unless you pass `loggerFactory`.

## Verify the result

1. Run a local OTLP viewer, for example the Aspire dashboard (see Local viewer in `chronicle-kernel-export.md`), and start the app with `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317`.
2. Send one `RegisterOrder` that appends. Pass when one trace holds the HTTP server span, `cratis.arc.command.execute` and the client append span, and `cratis.arc.command.duration` has a point for that command.
3. For a single append, check its span for the chosen event source ID policy. If a reactor handles the event, find its separate span by reactor ID, event store, namespace and sequence; it carries no event source or correlation ID.
4. Pass when a run without any endpoint exports nothing and starts cleanly.
5. If a span is missing, follow `troubleshooting.md`: subscription first, then sampler and endpoint.

## Gotchas

- Two setups, or a setup plus `UseOtlpExporter()`, export every signal twice.
- A hard-coded `ServiceName` hides a wrong deployment identity; it is only the fallback.
- The client append span sets Error on `concurrency_violation` and `constraint_violation`, while Arc records the same rejection as `append_rejected` without Error. Alert on Arc outcomes, not client append status.
- Arc folds command types and query names beyond 1,000 distinct values per process into `_other`; the SDK's series limit is separate.
- `cratis.arc.read_protection.events` tags `reason` with free text that can include event positions; drop it with a `TagKeys` policy before exporting at scale.
- MongoDB instruments exist under hyphenated names on `Cratis.Arc` and dotted names on `Cratis.Arc.MongoDB`; never sum both.
- In Legacy mode client spans carry no `cratis.*` keys, so queries on `cratis.event_store.name` find only Arc and kernel spans.

## Not supported in this SDK

- Chronicle client metrics: none. Use the kernel's append and observer metrics (`chronicle-kernel-export.md`).
- Read-side client spans (tail sequence number, reads, redaction, listing): none. Time them with an application-owned span.
- Correlation id in baggage or log scope: neither Arc nor the client adds it. Logs carry the active trace id; join logs to the request by trace id, then read `cratis.correlation_id` from the Arc span. To pass the id to a downstream Arc service, forward the correlation header.
- Native-telemetry alternative: not needed; every C# signal is OpenTelemetry.
