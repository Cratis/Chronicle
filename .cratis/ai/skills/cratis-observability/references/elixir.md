<!-- cratis-ai-managed: skills/cratis-observability/references/elixir.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Observability in Elixir

## Contents

- What Elixir gives you
- Setup
- Done check
- Arc signals
- Chronicle client spans
- Chronicle telemetry events
- Attaching handlers
- Correlation
- Event source ids
- Trace propagation
- Logging
- Application-authored signals
- Not supported in this SDK

## What Elixir gives you

The Chronicle client creates OpenTelemetry spans through the OpenTelemetry API, emits `:telemetry` events for the same operations and propagates trace context to the kernel. Arc emits `:telemetry` events and `Logger` metadata and creates no OpenTelemetry spans of its own. Every request Arc admits emits `[:cratis, :arc, :request, :admitted]` (`tenant`, `rehearsal`, `elevated?`), and each audited action emits `[:cratis, :arc, :audit]`. When the application has `opentelemetry_api`, an admitted request also tags the current span with `cratis.tenant`, `cratis.rehearsal` and `cratis.selection.elevated`, and each audited action adds a `cratis.audit` span event. Neither library creates OpenTelemetry metrics: metrics come from the `:telemetry` events. Names such as `MyApp`, `PlaceOrder`, `OrderPlaced` and `acme.shop` are illustrative.

## Setup

The Chronicle client depends only on the OpenTelemetry API. Until the host starts an SDK, every span and propagation call is a no-op. There is no Chronicle switch to enable tracing and no scope subscription call: the client takes its tracer, scope `Cratis.Chronicle.Client`, from the global provider.

1. Add the `opentelemetry` and `opentelemetry_exporter` Hex packages to the host application's dependencies.
2. Select the W3C propagator and the OTLP protocol:

   ```elixir
   # config/runtime.exs
   config :opentelemetry, text_map_propagators: [:trace_context]
   config :opentelemetry_exporter, otlp_protocol: :http_protobuf
   ```

3. Set `OTEL_SERVICE_NAME` and `OTEL_EXPORTER_OTLP_ENDPOINT` (the collector's OTLP/HTTP endpoint) in deployment configuration, never in code.
4. Add an OpenTelemetry instrumentation library for the web server or Phoenix so each request gets a server span. Arc adds none, and without it the Chronicle append spans are root spans.
5. Attach the `:telemetry` handlers when the application starts (see Attaching handlers), and forward their measurements to the application's metrics reporter.
6. Optional: start the observer lag reporter with the client option `observer_lag: [interval: 30_000]` (`true` uses the 15-second default). It also accepts `:namespace` and `:event_sequence_id`.

## Done check

Send one `PlaceOrder` command over HTTP. Done when the backend shows one trace that contains:

- the HTTP server span;
- below it, `cratis.chronicle.client.event_sequence.append` for a single-event command without schedules, or `cratis.chronicle.client.event_sequence.append_many` for several events of one source or any schedule;
- below that, the kernel's append span (kernel export is configured separately, see `references/chronicle-kernel-export.md`).

Your `[:arc, :command, :stop]` handler must also have seen `success?: true` for `MyApp.Orders.PlaceOrder`. A missing kernel span means propagation or kernel export; see Trace propagation.

## Arc signals

Arc wraps every command and query run in `:telemetry.span/3`. This covers HTTP, LiveView, `Cratis.Arc.execute/3` and `Cratis.Arc.Test`.

| Event | Metadata |
| --- | --- |
| `[:arc, :command, :start \| :stop]` | `command` (module), `correlation_id`, `rehearsal`; `:stop` adds `success?` |
| `[:arc, :query, :start \| :stop]` | `read_model` (module), `query` (name), `correlation_id`; `:stop` adds `success?` |

- `:stop` carries `duration` in native time units. Arc catches handler exceptions, logs them and returns them as results, so a failure is a `:stop` with `success?: false`, not an `:exception` event.
- `success?` is the only outcome. Validation, authorization, unavailability and errors are all `false`. Over HTTP, use the response status on the server span to tell them apart: 400 validation, 403 authorization, 503 retryable or unavailable, 500 error, and 202 for a query that is not ready.
- Counts include runs that are not user actions. A LiveView validate-only check emits a command run, and every push of an observable query re-runs the query and emits another query run. No metadata field distinguishes them.
- `command`, `read_model` and `query` are bounded and safe as metric dimensions. `correlation_id` never is.

## Chronicle client spans

| Span | Kind | Created for |
| --- | --- | --- |
| `cratis.chronicle.client.event_sequence.append` | client | A single-event append (`append`, `append_with_result`, `append_and_wait_for_completion`) |
| `cratis.chronicle.client.event_sequence.append_many` | client | `append_many`, `append_many_with_result`, `append_many_for_event_sources`, `append_many_with_schedules` and a non-empty unit-of-work commit |
| `cratis.chronicle.client.event_sequence.compensate` | client | `EventLog.compensate/3` |
| `cratis.chronicle.client.event_sequence.schedule_append` | client | `EventLog.schedule_append/5`: the registration, not the later delivery |
| `cratis.chronicle.client.reactor.handle` | consumer | Each event passed to a reactor's `handle/2` or `handle_replay/2` |
| `cratis.chronicle.client.reactor.handle_batch` | consumer | Each call of a reactor batch function |
| `cratis.chronicle.client.reducer.reduce` | consumer | Each event passed to a reducer's `reduce/3` |
| `cratis.chronicle.client.reducer.reduce_batch` | consumer | Each call of a reducer batch function |

Attributes:

- Append, append-many, schedule-append and compensate spans carry `cratis.event_store.name`, `cratis.event_store.namespace`, `cratis.event_sequence.id` and `cratis.correlation_id`. Append, schedule-append and compensate spans add `cratis.event_type.id`, and append-many spans add `cratis.event.count`. `cratis.event_source.id` appears only when enabled (see Event source ids).
- Per-event reactor and reducer spans carry `cratis.event_sequence.id`, `cratis.event_type.id`, `cratis.observer.id` and the handled event's `cratis.correlation_id`. Batch spans carry only `cratis.event_sequence.id` and `cratis.observer.id`.

Behaviour:

- A call that returns `{:error, _}` sets status Error. The description is a fixed classification: the error tuple's first atom or the struct's module. A raised exception adds an `exception` event carrying only `exception.type` and is re-raised. Messages, reasons and stacktraces are never recorded, and no `error.type` attribute is set.
- A reactor or reducer handler that raises is caught and becomes an error result, so it shows as status Error.
- Rejection and failure are not separated consistently. A rejected append-many or unit-of-work commit (constraint, concurrency or append errors) sets Error. A rejected single append does not. Decide between rejection and failure from the call's return value.
- Inside an active unit of work, appends are buffered and have no span of their own. The commit creates one `append_many` span carrying the unit of work's correlation id. A rollback or an empty commit creates no span.

## Chronicle telemetry events

Spans emit `:start`, `:stop` and `:exception`. Their `duration` is in native units.

| Event | Measurements | Metadata |
| --- | --- | --- |
| `[:cratis, :chronicle, :client, :append, …]` (append, append-many, commit, compensate) | `duration` | `event_sequence_id`, `event_count`; `error: true` on a `:stop` whose call returned `{:error, _}` |
| `[:cratis, :chronicle, :client, :schedule_append, …]` (`schedule_append/5`) | `duration` | `event_sequence_id`, `event_count`, `error` as above |
| `[:cratis, :chronicle, :client, :reactor, :handle, …]` | `duration` | `reactor_id`, `event_type_id`, `error` as above |
| `[:cratis, :chronicle, :client, :reactor, :handle_batch, …]` | `duration` | `reactor_id`, `function`, `event_count`, `error` |
| `[:cratis, :chronicle, :client, :reducer, :reduce, …]` | `duration` | `reducer_id`, `event_type_id`, `error` |
| `[:cratis, :chronicle, :client, :reducer, :reduce_batch, …]` | `duration` | `reducer_id`, `function`, `event_count`, `error` |
| `[:chronicle, :observer, :batch, :start \| :stop \| :exception]` | `duration` | `observer` (module), `kind` (`:reactor` or `:reducer`), `partition`, `batch_size` |
| `[:chronicle, :observer, :batch, :expired]` | `waited` (ms) | As above. The batch was answered as failed unhandled because Chronicle stopped waiting |
| `[:chronicle, :observer, :queue]` | `queue_depth`, `in_flight` | `observer`, `kind`. Emitted when a batch starts or finishes |
| `[:chronicle, :observer, :result, :send_failed]` | `count` | `observer`, `reason`. The observer reopens its stream |
| `[:chronicle, :observer, :lag]` | `lag`, `tail`, `last_handled` | `observer_id`, `type`, `running_state`, `event_sequence_id`, `client`. One per observer per poll, only with the lag reporter |

- Compensations are counted as appends. `error: true` has the same split as span status: use it to measure failed calls, not to count rejections.
- `partition` is usually the event source id, so never use it as a metric dimension or log field. Also never use `reason` as a dimension.
- Lag is the distance from the sequence tail to the observer's last handled event. Append duration says nothing about delivery. For a one-off reading, call `Cratis.Chronicle.Observers.Lag.measure/1` with `:client`, `:namespace` and `:event_sequence_id` (default `"event-log"`).

## Attaching handlers

One module attaches everything once, at application start, before the supervision tree starts:

```elixir
defmodule MyApp.Telemetry do
  require Logger

  @events [
    [:arc, :command, :stop],
    [:arc, :query, :stop],
    [:cratis, :chronicle, :client, :append, :stop],
    [:cratis, :chronicle, :client, :reactor, :handle, :stop],
    [:chronicle, :observer, :batch, :expired],
    [:chronicle, :observer, :lag]
  ]

  def attach, do: :telemetry.attach_many("my-app-cratis", @events, &__MODULE__.handle_event/4, nil)

  def handle_event([:arc, :command, :stop], %{duration: d}, meta, _),
    do: record("acme.shop.command.duration", seconds(d), command: inspect(meta.command), success: meta.success?)

  def handle_event([:arc, :query, :stop], %{duration: d}, meta, _),
    do: record("acme.shop.query.duration", seconds(d), query: meta.query, success: meta.success?)

  def handle_event([:cratis, :chronicle, :client, :append, :stop], %{duration: d}, meta, _),
    do: record("acme.shop.append.duration", seconds(d), failed: Map.get(meta, :error, false))

  def handle_event([:cratis, :chronicle, :client, :reactor, :handle, :stop], %{duration: d}, meta, _),
    do: record("acme.shop.reaction.duration", seconds(d), reactor: meta.reactor_id, failed: Map.get(meta, :error, false))

  def handle_event([:chronicle, :observer, :batch, :expired], %{waited: ms}, meta, _),
    do: Logger.warning("Chronicle stopped waiting for #{inspect(meta.observer)} after #{ms} ms")

  def handle_event([:chronicle, :observer, :lag], %{lag: lag}, meta, _),
    do: record("acme.shop.observer.lag", lag, observer: meta.observer_id)

  # Forward to the application's metrics reporter.
  defp record(_metric, _value, _tags), do: :ok

  defp seconds(native), do: System.convert_time_unit(native, :native, :microsecond) / 1_000_000
end
```

- Handlers run synchronously in the emitting process: the request or the observer dispatcher. Keep them fast.
- A handler that raises is detached and stays detached; only a `[:telemetry, :handler, :failure]` event and an error log report it. Match every event you attach.
- Use a remote capture (`&__MODULE__.handle_event/4`). Anonymous functions work but cost performance and log a warning.
- Handler ids are unique: attaching the same id again returns `{:error, :already_exists}`.

## Correlation

- **Arc** reads `x-correlation-id` (option `correlation_header`). It reuses a valid UUID, lowercased, and otherwise creates a new id. It echoes the id in the response header and as `correlationId` in the result. It puts the id in telemetry metadata and passes it as `correlation_id:` on every append it makes for the command's events, so the stored events carry it. `Cratis.Arc.execute/3` and the LiveView context generate an id unless you pass `correlation_id:`.
- **Direct Chronicle calls** take a per-call `correlation_id:` option, either a string or a `%Cratis.Chronicle.Correlation.CorrelationId{}`. Otherwise they use the process-scoped id: `Cratis.Chronicle.set_correlation_id/1`, `current_correlation_id/0`, and `clear_correlation_id/0`, which replaces the id with a fresh one.
- **Set it once per request or job.** When no id is set, every call generates a fresh one without storing it. Two appends then get different ids, and so can the span attribute and the stored event of a single append.
- **Units of work** take their own `correlation_id:` in `with_unit_of_work/2`, `decide/2` or `UnitOfWork.begin/1`. Without one they get a fresh id; they do not read the process id. The commit request and its span use it; read it back with `UnitOfWork.correlation_id/1`.
- **Reactors and reducers** receive the handled event's id as `context.correlation_id`.
- **No baggage.** Neither library puts the correlation id in OpenTelemetry baggage.

## Event source ids

This SDK has two modes: off (default) and raw.

```elixir
config :cratis_chronicle, trace_event_source_id: true
```

When enabled, `cratis.event_source.id` holds the unchanged id. It is added to append and append-many spans for one event source. It is never added to compensate, unit-of-work commit, reactor or reducer spans. The setting is read at each append. Keep it off whenever the id can identify a person, and enable it only where the tracing backend may hold that data. There is no hashed mode, so join spans by trace id or correlation id instead. The setting does not affect telemetry metadata (see `partition` above) or logs. Configure the kernel's mode separately in its deployment.

## Trace propagation

Every outbound gRPC call to the kernel carries W3C `traceparent` and `tracestate` for the span active in the calling process. They are injected through the SDK's configured text-map propagators, so `:trace_context` must be among them. The interceptor is always installed and does nothing without an SDK.

OpenTelemetry context, the process correlation id and Arc's Logger metadata all live in the calling process. `Task`, `spawn` and GenServer calls do not inherit them, so carry them explicitly:

```elixir
otel_ctx = OpenTelemetry.Ctx.get_current()
correlation_id = Cratis.Chronicle.current_correlation_id()

Task.async(fn ->
  OpenTelemetry.Ctx.attach(otel_ctx)
  Cratis.Chronicle.set_correlation_id(correlation_id)
  Cratis.Chronicle.append(order_id, %OrderShipped{carrier: "post"})
end)
```

A reactor's `handle/2` runs inside its `reactor.handle` span. Appends it makes, and events it returns, therefore join that span's trace. That trace is not linked to the append that caused the event, because the kernel does not store trace context on events.

## Logging

- **Chronicle client** logs through `Logger`:
  - `info`: the discovery summary at start; `debug` adds the full report;
  - `error`: event types failing validation (they raise instead with `strict_validation: true`);
  - `warning`: an event a reactor or reducer cannot decode;
  - `debug`: a skipped lag poll.

  The client adds no correlation metadata to its logs.
- **Arc** sets `:arc_correlation_id`, `:arc_tenant` (the resolved tenant) and `:arc_rehearsal` as Logger metadata while a run executes, then restores the previous metadata. Show them with `config :logger, :default_formatter, metadata: [:arc_correlation_id, :arc_tenant, :arc_rehearsal]`.
- **Arc error logs.** Arc logs a handler exception at `error` with its message and stacktrace. It logs an artifact's non-validation error at `warning` with the inspected value. Both can contain payload values, so redact or drop them before logs leave the machine. Keep `expose_exceptions` off outside development.

## Application-authored signals

- **Spans:** `require OpenTelemetry.Tracer` and wrap work in `OpenTelemetry.Tracer.with_span "acme.shop.payment.authorize" do … end`. The macro uses the tracer of the calling module's OTP application, so the scope is the application's own. Never create application spans with Chronicle's internal tracing helper: they would land in the `Cratis.Chronicle.Client` scope.
- **Around reactor and reducer handling:** use Chronicle middleware for timing, logging or spans. It is a module implementing `call(event, context, next)` that returns `next.(event, context)`. Register it for all reactors and reducers with `config :cratis_chronicle, middleware: [...]`, or for one module with the `middleware:` option of `use Cratis.Chronicle.Reactors.Reactor` or `use Cratis.Chronicle.Reducers.Reducer`. Global middleware is outermost. A raise fails the partition. In reducers, always return the result of `next`, because it is the model.

  ```elixir
  defmodule MyApp.Chronicle.CorrelationLogging do
    @behaviour Cratis.Chronicle.Middleware

    @impl true
    def call(event, context, next) do
      previous = Logger.metadata()
      Logger.metadata(correlation_id: context.correlation_id)

      try do
        next.(event, context)
      after
        Logger.reset_metadata(previous)
      end
    end
  end
  ```

- **Metrics:** build them from the `:telemetry` events under the application's own prefix, with durations in seconds, as in Attaching handlers.

## Not supported in this SDK

- **One-call setup, composing with an existing builder, metric views, health-check filtering, exception-detail switch:** configure the OpenTelemetry SDK, sampler and HTTP instrumentation yourself (Setup).
- **Arc OpenTelemetry spans, metrics and outcome values:** use the `[:arc, …]` events and the HTTP status. This also covers validation and authorization span events, the read-protection counter, database client metrics and observable-query metrics.
- **Name constants:** keep the event names once, in the module that attaches them.
- **Chronicle client OpenTelemetry metrics:** use the `:telemetry` events.
- **Read-side operation spans** (tail, reads, existence checks, redaction): wrap the call in an application span when you need it.
- **Client span naming mode:** only the `cratis.chronicle.client.*` names exist.
- **Hashed event source ids:** leave the id off.
- **A rollback span:** none exists.
- **A non-global tracer provider:** the client always uses the global one.
