<!-- cratis-ai-managed: skills/cratis-observability/references/typescript.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Observability in TypeScript

## Contents

- What TypeScript gives you
- Set up export
- Arc signals
- Correlation ids
- MongoDB client metrics
- Trace propagation
- Event source ids
- Verify the result
- Gotchas
- Not supported in this SDK

Names in examples (`orders-api`, `RegisterOrder`, `Orders`) are illustrative.

## What TypeScript gives you

`@cratis/arc.core` (scope `Cratis.Arc`) and `@cratis/chronicle` (scope `Cratis.Chronicle.Client`) use `@opentelemetry/api` only. They install no SDK, exporter, resource, context manager or propagator, so every signal is a no-op until the host starts one. The [Chronicle client signals](typescript-chronicle-client.md) reference lists its spans, metrics, constants and diagnostics logger; read it when the application uses `@cratis/chronicle`.

## Set up export

Install `@opentelemetry/api`, `@opentelemetry/sdk-node`, `@opentelemetry/sdk-metrics`, `@opentelemetry/exporter-trace-otlp-http`, `@opentelemetry/exporter-metrics-otlp-http`, `@opentelemetry/instrumentation`, `@opentelemetry/instrumentation-http` and, for an Express host, `@opentelemetry/instrumentation-express`. Put the SDK in its own module and load it before the application:

```typescript
// telemetry.ts — run with: node --import ./telemetry.js main.js
import { register } from 'node:module';
import { NodeSDK } from '@opentelemetry/sdk-node';
import { OTLPTraceExporter } from '@opentelemetry/exporter-trace-otlp-http';
import { OTLPMetricExporter } from '@opentelemetry/exporter-metrics-otlp-http';
import { PeriodicExportingMetricReader } from '@opentelemetry/sdk-metrics';
import { HttpInstrumentation } from '@opentelemetry/instrumentation-http';

register('@opentelemetry/instrumentation/hook.mjs', import.meta.url);

export const sdk = new NodeSDK({
    traceExporter: new OTLPTraceExporter(),
    metricReaders: [new PeriodicExportingMetricReader({ exporter: new OTLPMetricExporter() })],
    instrumentations: [new HttpInstrumentation()]
});
sdk.start();
```

```typescript
// main.ts
import { ArcApplication } from '@cratis/arc.core';
import { sdk } from './telemetry.js';

const app = await ArcApplication.createBuilder().build();
await app.run();          // returns after SIGINT/SIGTERM and a graceful stop
await sdk.shutdown();     // flush the last spans and metric points
```

- Deployment sets `OTEL_SERVICE_NAME=orders-api` and `OTEL_EXPORTER_OTLP_ENDPOINT`; the exporters and resource read them. Never set `service.name` in code.
- `NodeSDK` registers the W3C trace-context and baggage propagators, which the Chronicle client needs to reach the kernel.
- Arc and the Chronicle client resolve tracers and meters at call time, so their own signals work whatever the import order. HTTP and framework instrumentation only patch modules loaded after the SDK starts: in an ESM host register the loader hook as above; in CommonJS, `require('./telemetry')` first. Without the hook, load `node:http` and Express with `createRequire` after `sdk.start()`.
- Express adds `new ExpressInstrumentation()`; Fastify uses `@fastify/otel`; Hono on Node needs only HTTP instrumentation. `getNodeAutoInstrumentations()` from `@opentelemetry/auto-instrumentations-node` is the broad alternative.
- Change histogram buckets or the series limit with SDK Views (`ViewOptions` from `@opentelemetry/sdk-metrics`): select with `meterName: 'Cratis.Arc'` and `instrumentName`, set `aggregation: { type: AggregationType.EXPLICIT_BUCKET_HISTOGRAM, options: { boundaries } }` or `aggregationCardinalityLimit`.

## Arc signals

Arc never starts a server span: the host's HTTP instrumentation does, and Arc's spans are `INTERNAL` children of the active context. Routes the host serves outside Arc get no Arc spans.

| Span | Raised for | Attributes |
| --- | --- | --- |
| `cratis.arc.http.handle` | A recognised Arc endpoint | `http.request.method`, `http.route`, `cratis.correlation_id` |
| `cratis.arc.command.execute` | A command run | `cratis.arc.command.type`, `cratis.arc.command.outcome`, `command_type`, `cratis.correlation_id` |
| `cratis.arc.command.validate` | A validate-only run | as execute |
| `cratis.arc.command.filter` | The command validation and filter stage | `cratis.arc.command.type`, `command_type`, `cratis.correlation_id` |
| `cratis.arc.query.perform` | A snapshot query or opening an observable source | `cratis.arc.query.name`, `cratis.arc.query.outcome`, `cratis.arc.query.transport`, `query_name`, `cratis.correlation_id` |
| `cratis.arc.query.filter` | The query validation and filter stage | `cratis.arc.query.name`, `query_name`, `cratis.correlation_id` |
| `cratis.arc.query.subscribe` | The lifetime of an observable subscription | `cratis.arc.query.name`, `query_name`, `cratis.correlation_id` |
| `cratis.arc.identity.resolve` | Identity details provider resolution | `cratis.correlation_id` |

Every admitted request also tags the active span with `cratis.tenant`, `cratis.rehearsal` (absent for production) and `cratis.selection.elevated`, and each audited action adds a `cratis.audit` span event.

Observable emissions start no span; they are counted. `command_type` and `query_name` are deprecated duplicates of the canonical keys; build on the `cratis.arc.*` keys.

| Metric (meter `Cratis.Arc`) | Kind | Attributes |
| --- | --- | --- |
| `cratis.arc.command.duration` | Histogram, `s` | command type, command outcome |
| `cratis.arc.command.outcomes` | Counter, `{command}`; validate-only runs not counted | as duration |
| `cratis.arc.query.duration` | Histogram, `s`; snapshot run or observable source open | query name, transport, outcome |
| `cratis.arc.query.emissions` | Counter, `{emission}` | query name |
| `cratis.arc.subscription.duration` | Histogram, `s` | query name |
| `cratis.arc.operation.duration` | Deprecated histogram, every stage, tagged `operation` | legacy keys; never sum with the new histograms |

- Bucket advice for all histograms: `0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10` seconds.
- Each meter keeps at most 1,000 command types, 1,000 query names and 1,000 routes; further names become `_other`.
- Outcome (`OperationOutcome`), first match wins: `authorization` for unauthorized results; `cancelled` for an exception when the request's `AbortSignal` is aborted, otherwise `error`; `success` without validation issues; `append_rejected` for constraint or concurrency violations; otherwise `validation`.
- Transport (`QueryTransport`): `snapshot` for an ordinary result, including empty data; `observable` for an observable source, whatever the delivery protocol; `unknown` for a failure before a result existed.
- Status: execute, validate and perform spans get Error status for any exception result, `cancelled` included; `cratis.arc.http.handle` gets Error for responses of 500 and above. Validation, authorization and append rejections leave status unset. A thrown failure is recorded as an `exception` event with the type name only.
- Constants: `WellKnownTelemetryNames` (scope, span, attribute and instrument names), `OperationOutcome` and `QueryTransport` from `@cratis/arc.core`. No span is emitted for `WellKnownTelemetryNames.queryEmissionSpan`; do not build dashboards on it.

## Correlation ids

Arc reads `X-Correlation-ID`, reuses a valid non-empty UUID (lower-cased) or creates one, and echoes it on the response. Change the header with `correlationId: { httpHeader: 'X-Request-ID' }` in `ArcOptions`, `Cratis:Arc:CorrelationId:HttpHeader` in `appsettings.json` or `Cratis__Arc__CorrelationId__HttpHeader`. The header is not a trace-context propagator.

Log server-side failures with the `logger` option; it receives the error and the correlation id and never writes detail into a redacted response:

```typescript
const builder = ArcApplication.createBuilder({
    logger: (error, correlationId) => log.error({ err: error, correlationId }, 'Arc request failed')
});
```

`log` is the host's structured logger, such as pino. The serialized error can hold sensitive detail; treat the log store accordingly.

With `withChronicle`, every command runs with Chronicle's correlation set to Arc's id, so its appends, events and client spans carry the same `cratis.correlation_id`. Outside Arc, see Correlation in `typescript-chronicle-client.md`.

## MongoDB client metrics

MongoDB clients that Arc creates from `server` or `serverResolver` report on meter `Cratis.Arc.MongoDB`, each with a `Server` attribute: `mongodb-open-connections` (with `state` `open` or `checked_out`), `mongodb-connections-in-pool`, `mongodb-commands` (in flight), `mongodb-failed-connections` and `mongodb-aggregated-commands`. A client you pass as `client` is not instrumented. Subscribe the meter only if you chart database pressure from the application.

## Trace propagation

The Chronicle client injects the active context into every gRPC call with the host's propagator, so the client's append span and the kernel's append span join the command's trace without gRPC instrumentation. Outgoing baggage is reduced to `cratis.correlation_id`; other baggage never reaches the kernel. Details in `typescript-chronicle-client.md`.

## Event source ids

Off by default. Opt in per client with `telemetry.eventSourceId` on the Chronicle options:

| Value | Recorded on spans |
| --- | --- |
| absent | Nothing (the `Omitted` mode) |
| `{ mode: 'raw' }` | The identifier unchanged |
| `{ mode: 'hmac', key }` | Lowercase hex HMAC-SHA256, 64 characters; `key` is a non-empty `Uint8Array` or `Buffer` |

```typescript
const options = ChronicleOptions.fromConnectionString(process.env.CHRONICLE_CONNECTION!, {
    telemetry: { eventSourceId: { mode: 'hmac', key: new TextEncoder().encode(process.env.EVENT_SOURCE_ID_HASH_KEY!) } }
});
```

- The kernel and .NET clients keep the first 32 hex characters of the same HMAC over the UTF-8 key string. Give the kernel the same key (at least 32 characters) and compare the first 32 characters of this client's value; or join by trace id.
- An unknown mode or an empty key throws when the options are constructed. Multi-source batches never record the event source identifiers. `completeStream` still records the raw stream ID independently of this policy; see Spans in the Chronicle client signals reference.
- `withChronicle({ connectionString, eventStore })` builds its client without `telemetry`; to set it, create the client yourself (Use a configured client with Arc in `typescript-chronicle-client.md`).

## Verify the result

Send one `RegisterOrder` that appends. Done when one trace holds the host's HTTP server span, then `cratis.arc.http.handle` → `cratis.arc.command.execute` → `cratis.chronicle.client.event_sequence.append_many`, with the kernel's append span beneath it, and `cratis.arc.command.duration` has a point with `cratis.arc.command.outcome=success`. Locally, swap the exporters for `InMemorySpanExporter` with `SimpleSpanProcessor` and assert parentage.

## Gotchas

- `cratis.arc.http.handle` not under the server span: HTTP or framework instrumentation was loaded after the modules it patches; fix the load order.
- Only Arc spans, no HTTP span: no HTTP instrumentation is registered.
- Missing the final metric points: `sdk.shutdown()` was not awaited after the app stopped.
- Dashboards doubling: do not add `cratis.arc.operation.duration` to the command or query histograms.

## Not supported in this SDK

- One-call setup, composing with an existing builder, health-check filtering, metric policies and exception-detail logs: build the `NodeSDK` as above; drop health probes with a sampler or the HTTP instrumentation's ignore option.
- Arc spans for authorize, provide, handle, each validator, controller actions or query pushes: use `cratis.arc.command.filter`, `cratis.arc.command.execute` and `cratis.arc.query.emissions`.
- Validation and authorization span events: read the outcome attribute; log the result's messages in the application if you need them.
- Read-protection counter: none; audit in application code.
- Correlation in Arc's baggage: Arc records it as an attribute; the Chronicle client puts it in baggage.
- Unit-of-work, reactor and reducer spans: see Not supported in `typescript-chronicle-client.md`.
