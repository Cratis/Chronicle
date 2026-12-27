<!-- cratis-ai-managed: skills/cratis-observability/references/typescript-chronicle-client.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Chronicle client signals in TypeScript

## Contents

- Spans
- Metrics
- Correlation
- Propagation details
- Diagnostics logger
- Use a configured client with Arc
- Not supported

Names in examples (`Orders`, `OrderRegistered`, `RegisterOrder`) are illustrative.

## Spans

Tracer `Cratis.Chronicle.Client`. Each built-in operation produces one `CLIENT` span; names are in `WellKnownTelemetryNames.conventionSpans` from `@cratis/chronicle`.

| Span | Operation |
| --- | --- |
| `cratis.chronicle.client.event_sequence.append`, `.append_many` | Append one event or a batch (an Arc command commits with `append_many`) |
| `cratis.chronicle.client.event_sequence.get_tail_sequence_number`, `.has_events_for`, `.get_for_event_source_id_and_event_types`, `.get_from_sequence_number`, `.get_page`, `.get_metadata_at`, `.get_from_sequence_number_with_erased_properties`, `.is_stream_completed`, `.get_closed_streams`, `.verify_content` | Reads |
| `cratis.chronicle.client.event_sequence.compensate`, `.redact`, `.redact_for_event_source`, `.copy_for_event_source`, `.complete_stream` | Maintenance |
| `cratis.chronicle.client.event_store.get`, `.list`, `.get_namespaces` | Event store lookups |

Attributes (`WellKnownTelemetryNames.attributes`): `cratis.correlation_id`, `cratis.event_store.name`, `cratis.event_store.namespace`, `cratis.event_sequence.id`, `cratis.event_sequence.number` (only when a safe integer; `chronicle.sequence_number` keeps the exact string), `cratis.event_type.id`, `cratis.event_type.generation`, `cratis.event_source.type`, `cratis.event_source.id` (opt-in), `cratis.event.count`, `cratis.chronicle.event_sequence.has_events` (the boolean result of `hasEventsFor`), `cratis.chronicle.event_stream.type` and `cratis.chronicle.event_stream.id` (on `completeStream`). The stream ID is raw even when event source IDs are omitted or hashed. Do not use personal data as stream IDs; remove the stream ID attribute before export if it can identify someone.

A returned constraint or concurrency violation leaves the span `OK`. A thrown failure sets Error, `error.type` and an `exception` event carrying `exception.type` only, never a message or stack. `telemetry.spanNames` is accepted but changes nothing; leave it out.

## Metrics

Meter `Cratis.Chronicle.Client`; names in `WellKnownTelemetryNames.metrics`. The client records:

| Metric | Unit |
| --- | --- |
| `cratis.chronicle.event_sequence.appended` | `{event}` |
| `cratis.chronicle.event_sequence.batch_appends` | `{operation}` |
| `cratis.chronicle.event_sequence.append_duration`, `.append_many_duration` | `s`; completed calls, returned rejections included |
| `cratis.chronicle.event_sequence.constraint_violations` | `{violation}` |
| `cratis.chronicle.event_sequence.append_errors` | `{error}` |
| `cratis.chronicle.event_store.retrievals` | `{operation}`; one count per successful `getEventStore`, including cached stores |

Append dimensions are event store, namespace, event sequence and, for single appends, event type; never an event source or correlation ID. Retrievals are tagged by event store and namespace only. `ChronicleConventionMetrics` exposes the convention instruments, including `eventStoreRetrievals`. Prefer it over `ChronicleMetrics` when recording convention names only. `ChronicleTracer`, `ChronicleMeter`, `ChronicleInstrumentationName` and `ChronicleMeterName` expose the scope.

## Correlation

Inside an Arc command the correlation is set for you. Elsewhere, scope it or override it per append:

```typescript
import { CorrelationId, correlationIdManager } from '@cratis/chronicle';

await correlationIdManager.run(new CorrelationId(messageId), () =>
    store.eventLog.append(orderId, new OrderRegistered('A-17')));

await store.eventLog.append(orderId, new OrderRegistered('A-17'), { correlationId: messageId });
```

The resolved ID goes on append spans and in baggage as `cratis.correlation_id`, and onto the stored event. Other supported client operation spans inside a correlation scope also carry the attribute.

## Propagation details

- Covers unary calls, compatibility checks, keep-alives, server and bidirectional streams, authentication retries and reconnects. Stale `traceparent`, `tracestate` and `baggage` metadata is replaced; other metadata is kept.
- The client installs no global propagator and has no private fallback: without a host propagator nothing crosses to the kernel.
- Keep-alives, reactor and reducer observation, re-observation timers and reconnects start without the caller's trace or correlation. A stream carries the context of when it opened, not of each event.

## Diagnostics logger

Set `logger` (an `IChronicleLogger`) in the client options. Its synchronous `log(entry)` receives a `ChronicleLogEntry`: `category` (prefixed `@cratis/chronicle/`), `level` (`ChronicleLogLevel`: `Verbose`, `Debug`, `Info`, `Warn`, `Error`, string values `verbose`…`error`), `message` and `attributes`. Attributes hold `cratis.correlation_id` when scoped, `trace_id` and `span_id` when a span is active, `error.type`, `exception.type` and, for gRPC failures, `rpc.grpc.status_code`; never messages, stacks or payloads. A failing sink does not affect calls.

```typescript
const options = ChronicleOptions.fromConnectionString(process.env.CHRONICLE_CONNECTION!, {
    logger: { log: entry => log[entry.level === 'verbose' ? 'trace' : entry.level](
        { category: entry.category, ...entry.attributes }, entry.message) }
});
```

`log` is the host's pino logger. Without `logger`, `DiagChronicleLogger` forwards to OpenTelemetry `diag`, which discards everything until the host calls `diag.setLogger(new DiagConsoleLogger(), DiagLogLevel.WARN)`. Use one path, not both.

## Use a configured client with Arc

`withChronicle({ connectionString, eventStore })` accepts neither `telemetry` nor `logger`. Create the client, giving it what Arc would install, and pass it in:

```typescript
import { ChronicleClient, ChronicleOptions } from '@cratis/chronicle';
import { ArcApplication } from '@cratis/arc.core';
import { ChronicleArtifacts, reactorCommandResultHandler } from '@cratis/arc.chronicle';

const artifacts = new ChronicleArtifacts();
for (const type of [OrderRegistered, RegisterOrder]) artifacts.register(type);

let app: ArcApplication | undefined;
const client = new ChronicleClient(ChronicleOptions.fromConnectionString(process.env.CHRONICLE_CONNECTION!, {
    clientArtifactsProvider: artifacts,
    discoveryPatterns: [],
    reactorResultHandler: reactorCommandResultHandler(() => app!.server, 'Orders'),
    telemetry: { eventSourceId: { mode: 'hmac', key } },
    logger
}));

const builder = ArcApplication.createBuilder();
builder.withChronicle({ client, eventStore: 'Orders' });
builder.add(OrderRegistered, RegisterOrder);
app = await builder.build();
```

`key` and `logger` are the values from the earlier examples. Arc never changes or disposes this client: set any read model naming policy and, with `activateArtifactsInScopes`, `artifactActivator: chronicleArtifactActivator(() => app!.server, 'Orders')` on these options, and dispose the client yourself.

## Not supported

- Unit-of-work commit and rollback spans: find the commit as the command's `append_many` span.
- Reactor and reducer handling spans: time observer work in the handler with your own tracer, and inspect the observer's state in the kernel.
- Links from observer work to the append that caused it: search by correlation id or event sequence number.
- Passing a non-global OpenTelemetry instance: the client uses the global API; register the SDK globally.
