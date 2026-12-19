<!-- cratis-ai-managed: skills/cratis-observability/references/csharp-arc-and-chronicle-signals.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Arc and Chronicle signals in C#

## Contents

- Arc
- Arc validation, authorization and read protection
- Chronicle client

## Arc

Activity source and meter: `Cratis.Arc`. MongoDB meter: `Cratis.Arc.MongoDB`.

| Span | Meaning |
| --- | --- |
| `cratis.arc.command.execute` | Whole command execution |
| `cratis.arc.command.validate` | A command validated without being run |
| `cratis.arc.command.filter`, `cratis.arc.command.authorize`, `cratis.arc.command.provide`, `cratis.arc.command.handle` | Pipeline stages inside `execute` |
| `cratis.arc.validator.invoke` | One validator |
| `cratis.arc.query.perform`, `cratis.arc.query.filter`, `cratis.arc.query.push` | Query execution, query filter and observable push |
| `cratis.arc.identity.resolve` | Identity details resolved for a request |
| `cratis.arc.command.action`, `cratis.arc.query.action` | Controller-based actions (server spans) |

| Attribute | Meaning |
| --- | --- |
| `cratis.arc.command.type`, `cratis.arc.command.outcome`, `cratis.arc.command.key.type` | Command identity and result |
| `cratis.arc.query.name`, `cratis.arc.query.transport`, `cratis.arc.query.outcome` | Query identity, transport and result |
| `cratis.correlation_id` | Business correlation id |
| `cratis.tenant.id` | Tenant; query this key, not `cratis.tenant`. Span attribute only, never resource or baggage |
| `http.route` | Route template, never a concrete URL |

| Metric | Kind and unit | Tags |
| --- | --- | --- |
| `cratis.arc.command.duration` | Histogram, `s` | Command type, outcome |
| `cratis.arc.command.outcomes` | Counter, `{command}` | Command type, outcome |
| `cratis.arc.query.duration` | Histogram, `s` | Query name, transport, outcome |
| `cratis.arc.query.subscriptions` | Up-down counter of open subscriptions, `{subscription}` | Query name, transport |
| `cratis.arc.query.pushes` | Counter, `{push}` | Query name, transport |

The tags use the attribute keys in the table above. `cratis.arc.query.transport` is one of `snapshot`, `observable`, `websocket`, `sse` or `unknown`.

The `Cratis.Arc.MongoDB` meter publishes connection and command instruments:

| Metric | Kind |
| --- | --- |
| `mongodb.open.connections`, `mongodb.checked.out.connections`, `mongodb.connections.in.pool`, `mongodb.commands` | Gauges |
| `mongodb.failed.connections`, `mongodb.aggregated.commands`, `mongodb.watch.changes` | Counters |

Arc records at most 1,000 distinct command types or query names per metric and folds the rest into `_other`. A command rejected by validation or authorization does not fail the span; the outcome attribute carries the rejection.

## Arc validation, authorization and read protection

| Signal | Kind | Meaning |
| --- | --- | --- |
| `cratis.arc.validator.invoke` | Span | One validator ran; attributes `cratis.arc.validator.type` and `cratis.arc.validation.result_count` |
| `cratis.arc.validation.failed` | Span event | A validation result was produced; attributes `cratis.arc.validation.severity`, `cratis.arc.validation.members`, `cratis.arc.validation.reason`, `cratis.arc.validation.reason_detail` |
| `cratis.arc.authorization.denied` | Span event | The operation was refused by authorization |
| `cratis.arc.read_protection.events` | Counter (meter `Cratis.Arc.ReadProtection`) | Read-protection decisions, tagged `command`, `category`, `model` and free-text `reason` |
| `exception` | Span event | An unexpected error; attribute `exception.type`, never the message |

## Chronicle client

Scope: `Cratis.Chronicle.Client`. Subscribe it in the same tracing setup as the exporter (see Set up export in the C# reference). Names below use the default C# naming mode. See Chronicle client spans in the C# reference for Convention mode.

| Span | Kind | Attributes |
| --- | --- | --- |
| `client.event_sequence.append` | Client | `event_store_name`, `namespace_name`, `event_sequence_id`, `event_source_type`, `event_source_id` (per the tracing mode) |
| `client.event_sequence.append_many` | Client | `event_store_name`, `namespace_name`, `event_sequence_id` |
| `client.reactor.handle` | Consumer | `event_store_name`, `namespace_name`, `event_sequence_id`, `reactor_id` |
| `client.reducer.handle` | Consumer | `event_store_name`, `namespace_name`, `event_sequence_id`, `reducer_id` |
| `client.unit_of_work.commit`, `client.unit_of_work.rollback` | Client | `correlation_id` |

Failed operations set Error status and `error.type`, never a message. Append spans carry `cratis.chronicle.append.outcome`.

Join Arc command and client append spans by trace id: append and handler spans carry no correlation id. Search the Arc command by `cratis.correlation_id`; the unit-of-work spans carry `correlation_id`. Find observers by store, namespace, sequence and observer identifier.

Event source id spellings: kernel spans carry both `cratis.event_source.id` and `cratis.eventsource.id`; default client append spans carry `event_source_id`. Omission or hashing is configured separately on the client and the kernel (see `chronicle-kernel-export.md`).
