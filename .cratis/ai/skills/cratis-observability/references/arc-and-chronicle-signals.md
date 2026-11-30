<!-- cratis-ai-managed: skills/cratis-observability/references/arc-and-chronicle-signals.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Arc and Chronicle signals

Check signal names in the release you consume.

## Arc

Activity source and meter: `Cratis.Arc`. MongoDB meter: `Cratis.Arc.MongoDB`.

| Span | Meaning |
| --- | --- |
| `cratis.arc.command.execute` | Whole command execution |
| `cratis.arc.command.validate`, `.filter`, `.authorize`, `.provide`, `.handle` | Pipeline stages |
| `cratis.arc.validator.invoke` | One validator |
| `cratis.arc.query.perform`, `cratis.arc.query.push` | Query execution and observable push |
| `cratis.arc.command.action`, `cratis.arc.query.action` | Controller-based actions (server spans) |

| Attribute | Meaning |
| --- | --- |
| `cratis.arc.command.type`, `cratis.arc.command.outcome`, `cratis.arc.command.key.type` | Command identity and result |
| `cratis.arc.query.name`, `cratis.arc.query.transport`, `cratis.arc.query.outcome` | Query identity, transport and result |
| `cratis.correlation_id` | Business correlation id |
| `cratis.tenant.id` | Tenant (also legacy `cratis.tenant`); span attribute only, never resource or baggage |
| `http.route` | Route template, never a concrete URL |

| Metric | Kind |
| --- | --- |
| `cratis.arc.command.duration` | Histogram, seconds |
| `cratis.arc.command.outcomes` | Counter |
| `cratis.arc.query.duration` | Histogram, seconds |
| `cratis.arc.query.subscriptions` | Up-down counter of open subscriptions |
| `cratis.arc.query.pushes` | Counter |

Arc records at most 1,000 distinct command types or query names per metric and folds the rest into `_other`. A command rejected by validation or authorization does not fail the span; the outcome attribute carries the rejection.

## Chronicle .NET client

Activity source: `Cratis.Chronicle.Client`. Registration: `AddCratisOpenTelemetry` covers it through `Cratis.*`. Without it, `AddCratisChronicleInstrumentation()` (package `Cratis.Chronicle.AspNetCore`, namespace `Cratis.Chronicle.AspNetCore.OpenTelemetry`) or `AddSource("Cratis.Chronicle.Client")` is required, in the same tracing configuration as the exporter.

| Span | Scope attributes |
| --- | --- |
| `client.event_sequence.append` | `event_store_name`, `namespace_name`, `event_sequence_id`, `event_source_type`, `event_source_id` (when traced) |
| `client.event_sequence.append_many` | `event_store_name`, `namespace_name`, `event_sequence_id` |
| `client.reactor.handle` | `event_store_name`, `namespace_name`, `event_sequence_id`, `reactor_id` |
| `client.reducer.handle` | `event_store_name`, `namespace_name`, `event_sequence_id`, `reducer_id` |
| `client.unit_of_work.commit`, `client.unit_of_work.rollback` | `correlation_id` |

Failed append and handle operations set Error status and `error.type` without messages. Append spans carry `cratis.chronicle.append.outcome`: `success`, `error`, `concurrency_violation` or `constraint_violation`.

Join Arc command and client append spans by trace id. Search the Arc command by `cratis.correlation_id` or the unit-of-work spans by `correlation_id`. Append and observer spans do not carry that attribute; find observers by store, namespace, sequence and observer identifier.

Kernel spans call the event source id `cratis.eventsource.id`; client spans use `event_source_id`. Configure identifier exposure separately on the client and kernel.
