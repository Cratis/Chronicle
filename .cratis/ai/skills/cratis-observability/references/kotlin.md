<!-- cratis-ai-managed: skills/cratis-observability/references/kotlin.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Observability in Kotlin

## Contents

- Setup
- Chronicle client spans
- Arc observations
- Correlation
- Trace propagation
- Event source ids
- Own instrumentation
- Verify
- Gotchas
- Not supported in this SDK

Names in the examples (`Contoso`, `orders`, `RegisterOrder`, `OrderRegistered`) are illustrative.

## Setup

A Kotlin host has two Cratis signal sources, wired differently:

- **Chronicle client**: spans through the OpenTelemetry API under the scope `Cratis.Chronicle.Client` (`WellKnownTelemetryNames.SCOPE`). Its tracer comes from `ChronicleOptions.openTelemetry`, otherwise from `GlobalOpenTelemetry` once that is registered. Without an SDK it records nothing and fails nothing.
- **Arc**: Micrometer observations from `io.cratis:arc-observability-spring-boot-starter`. They become spans through Micrometer Tracing and timers through a meter registry.

This SDK has no scope subscription step. When the client can see the SDK, it exports `Cratis.Chronicle.Client` spans.

**Check the resolved `io.cratis:chronicle` version.** The names below are those of client 7.21.0 and later. The Arc Chronicle starter can resolve an older client, which uses the scope `io.cratis.chronicle` and `Chronicle …` span names, records raw event source ids and exception messages, leaves a rejected append's span unset, and sends no trace context to the kernel.

**Default: a Spring Boot host with Arc and Chronicle.**

1. Add `io.cratis:arc-observability-spring-boot-starter` as a separate dependency; the Arc and combined Cratis starters do not include it.

   Then add Spring Boot's OpenTelemetry tracing support with OTLP export (Micrometer Tracing's OpenTelemetry bridge `io.micrometer:micrometer-tracing-bridge-otel` and `io.opentelemetry:opentelemetry-exporter-otlp`, plus the Spring Boot starter that auto-configures them), and set the service name and OTLP endpoint through Spring Boot's tracing and OTLP properties. Arc selects no exporter. Done when the application context holds an `ObservationRegistry` and an `OpenTelemetry` bean. The Arc starter stays inactive without an `ObservationRegistry` bean or when it is `ObservationRegistry.NOOP`.

2. Give Chronicle the host's `OpenTelemetry`. Spring keeps its SDK in an `OpenTelemetry` bean. If that SDK is not registered globally, Chronicle spans go nowhere and nothing reports it. Post-process the starter's `ChronicleOptions` so that nothing else about it changes:

   ```kotlin
   @Configuration
   class ChronicleTelemetryConfiguration {
       companion object {
           @Bean
           @JvmStatic
           fun chronicleTelemetry(openTelemetry: ObjectProvider<OpenTelemetry>): BeanPostProcessor =
               object : BeanPostProcessor {
                   override fun postProcessAfterInitialization(bean: Any, beanName: String): Any {
                       if (bean !is ChronicleOptions) return bean
                       val sdk = openTelemetry.ifAvailable ?: return bean
                       return bean.copy(openTelemetry = sdk)
                           .withReadModelNamingPolicy(bean.readModelNamingPolicy)
                           .withDefaultGraphSinkTypeId(bean.defaultGraphSinkTypeId)
                           .withMultiplexObservation(bean.multiplexObservation)
                           .withObserverDeliveryScopes(bean.observerDeliveryScopes)
                           .withAppendOutcomeObservers(bean.appendOutcomeObservers)
                   }
               }
       }
   }
   ```

   The `with…` calls restore the settings that `copy` drops. Every Cratis Spring Boot starter that connects to Chronicle uses this one `ChronicleOptions` bean.

3. Run one command and check the result as described in Verify.

**Without Spring.** Call `AutoConfiguredOpenTelemetrySdk.initialize()` (from `io.opentelemetry:opentelemetry-sdk-extension-autoconfigure`, plus `opentelemetry-exporter-otlp`) before the first append or handled event. It reads the standard `OTEL_*` variables and registers the SDK globally, so the client needs nothing more. The OpenTelemetry Java agent also registers globally. To use an instance that is not global, set it when you construct the options:

```kotlin
val options = ChronicleOptions(
    connectionString = ChronicleConnectionString.parse(connectionString),
    openTelemetry = openTelemetry,
)
```

## Chronicle client spans

Append spans are `CLIENT` and children of whatever span is current. Reactor and reducer spans are `CONSUMER` roots. Each becomes the current span while it runs. The names are constants on `WellKnownTelemetryNames` (`io.cratis.chronicle.diagnostics`).

| Span | Produced when |
| --- | --- |
| `cratis.chronicle.client.event_sequence.append` (`APPEND`) | One event is appended |
| `cratis.chronicle.client.event_sequence.append_many` (`APPEND_MANY`) | A batch is appended, including each event-source group a unit of work commits |
| `cratis.chronicle.client.event_sequence.schedule_append` (`SCHEDULE_APPEND`) | An append is scheduled |
| `cratis.chronicle.client.event_sequence.compensate` (`COMPENSATE`) | An event is compensated |
| `cratis.chronicle.client.reactor.handle` (`REACTOR_HANDLE`) | A reactor handles one event or a batch; also covers the reactor middlewares |
| `cratis.chronicle.client.reducer.handle` (`REDUCER_HANDLE`) | A reducer folds one event or a batch |

| Attribute | On |
| --- | --- |
| `cratis.event_sequence.id` | Every span |
| `cratis.correlation_id` | Every append span, single-event reactor and reducer spans |
| `cratis.event_type.id`, `cratis.event_type.generation` | Single and schedule append, compensate, single-event reactor and reducer |
| `cratis.event_store.name`, `cratis.event_store.namespace` | Every append span |
| `cratis.observer.id`, `cratis.observer.type` (`reactor` or `reducer`) | Every reactor and reducer span |
| `cratis.event_sequence.number`, `cratis.replay` | Single-event reactor and reducer |
| `cratis.event.count` | Batch append, batch reactor and reducer |
| `cratis.chronicle.event_sequence.outcome` | Every append span: `success`, `rejected`, `error`, `cancelled` |
| `cratis.chronicle.observer.outcome` | Every reactor and reducer span: `success`, `error`, `cancelled` |
| `error.type` | Failed spans |

The older `chronicle.*` attributes are still emitted beside these, but are deprecated and will be removed. Do not build on them.

- **Errors.** A rejected append (`AppendResult.isSuccess == false`) sets status Error with `error.type=rejected`: constraint violations, concurrency violations and kernel-reported errors are all rejections. A thrown exception sets status Error with its class in `error.type` and in an `exception` event; its message and stack are never recorded. A batch handler that fails or defers event sources through the batch outcomes leaves its span unset.
- **Observer spans are roots.** They are not children of the append that produced the event. Find them by `cratis.correlation_id`, or by `cratis.observer.id` together with `cratis.event_sequence.number`.
- **No unit-of-work span.** A commit appears only as its `append_many` spans.

## Arc observations

The starter decorates the `CommandPipeline`, `QueryPipeline`, `ObservableQueryPipeline`, `Authentication`, `IdentityDetailsProvider` and `AsyncIdentityDetailsProvider` beans, whether the application or Arc supplies them. It replaces none of them.

| Observation (`ArcObservationNames`) | Span name (contextual name) | `arc.operation` | `arc.outcome` values |
| --- | --- | --- | --- |
| `arc.command` (`COMMAND`) | `execute <command class>`, `validate <command class>` | `execute`, `validate` | `success`, `invalid`, `unauthorized`, `error`, `cancelled` |
| `arc.query` (`QUERY`) | `perform <query name>` | `perform` | `success`, `invalid`, `unauthorized`, `not_ready`, `error`, `cancelled` |
| `arc.observable.query` (`OBSERVABLE_QUERY`) | `open <query name>`, `subscription <query name>`, `emission <query name>` | `open`, `subscription`, `emission` | open: `opened` or the query outcome; subscription: `completed`, `cancelled`, `error`; emission: the query outcomes |
| `arc.authentication` (`AUTHENTICATION`) | `authenticate` | `authenticate` | `authenticated`, `anonymous`, `rejected`, `error`, `cancelled` |
| `arc.identity.details` (`IDENTITY_DETAILS`) | `provide identity details` | `provide` | `authorized`, `unauthorized`, `error`, `cancelled` |

- **Tags** (`ArcObservationTags`) are all low-cardinality: `arc.operation` (`OPERATION`), `arc.outcome` (`OUTCOME`), `arc.artifact` (`ARTIFACT`, the fully qualified command class) on commands, and `arc.query` (`QUERY`, the query name) on queries. Outcome values have no constants.
- **Metrics.** With a meter registry, Micrometer records a timer for each observation name (for example `arc.command`), tagged as above. It also records an `<name>.active` long-task timer, so `arc.observable.query.active` with `arc.operation=subscription` counts open subscriptions.
- **Failure.** Only `error` fails the span. A thrown exception is attached to the observation. A returned result that holds exceptions attaches a generic error. Inside a command, a Chronicle constraint or concurrency violation surfaces as `invalid` and an append error as `error`; there is no separate append-rejected outcome.
- **Nesting.** Arc reopens the observation scope on every coroutine resume. Through the OpenTelemetry bridge, Chronicle append spans and other instrumented calls made from a handler therefore nest under the Arc span.
- **Cardinality** is bounded by the number of command and query types, and nothing folds excess values. Never generate command classes or query names dynamically.
- **Never recorded.** Arc's observations never record command values, query arguments, tenant or user identifiers, claims, headers or cookies. With OpenTelemetry on the classpath and observations enabled (an `ObservationRegistry` bean, `cratis.arc.observability.enabled` not `false`), `ArcObservabilityAutoConfiguration` also registers `OpenTelemetryAuditTelemetry`, which, unless the application defines its own `AuditTelemetry`, tags the current span of each admitted request, when that span is valid, with `cratis.tenant`, `cratis.rehearsal` and `cratis.selection.elevated` (an empty tenant or absent rehearsal is left out), and adds a `cratis.audit` span event per audited action, so the tenant does reach spans. Without those conditions Arc registers no such telemetry and adds no tenant to spans. User identifiers, claims, headers and cookies stay off. HTTP server spans come from Spring's own request observation, not from Arc.

## Correlation

- **One id per request.** The Arc Spring Boot starter's host-wide filter reads the header named by `cratis.arc.correlation-header` (default `X-Correlation-ID`). It reuses the value only when it is a UUID, otherwise it creates a new one, and it echoes the id on the response. Read it with `CommandContext.correlationId` or `QueryContext.correlationId` in a handler, and with `ArcCorrelation.of(request)` in a plain controller.
- **Into Chronicle.** Arc's Chronicle integration stores this id with every event that a command appends.
- **Logs.** The filter puts the id into SLF4J MDC under `arc.correlation_id` (`ArcCorrelation.LOGGING_KEY`), but only on the servlet thread. The observability starter also binds it on every coroutine resume. Add `%X{arc.correlation_id}` to the log pattern.
- **Observation and baggage.** The starter adds the id to the context of command and query observations (never as a tag). When the OpenTelemetry API is on the classpath, it also adds the id to baggage as `arc.correlation_id`. The id reaches downstream services only if the host's propagators include W3C baggage. This is the only value allowed in baggage.
- **Not on Arc spans.** Chronicle append and single-event observer spans carry the id as `cratis.correlation_id`. To search other spans by it, copy the baggage entry in a `SpanProcessor.onStart` with `Baggage.fromContext(parentContext).getEntryValue(ArcObservationTags.CORRELATION_ID)`. This covers spans started inside a handler. The Arc span itself starts before the baggage is set.
- **Chronicle without Arc.** Pass `AppendOptions(correlationId = id)` on each append. Otherwise the client uses its thread-bound `correlationIdManager`, which a suspending caller cannot rely on.

| Property | Default | Set it to |
| --- | --- | --- |
| `cratis.arc.observability.enabled` | `true` | `false` to leave every pipeline bean undecorated |
| `cratis.arc.observability.correlation-baggage-enabled` | `true` | `false` when the host owns baggage |
| `cratis.arc.observability.correlation-logging-enabled` | `true` | `false` when the host owns MDC |
| `cratis.arc.correlation-header` | `X-Correlation-ID` | Another header name; blank is rejected |

```yaml
cratis:
  arc:
    observability:
      correlation-baggage-enabled: false
```

## Trace propagation

The client injects the current span's trace context into every gRPC call, using the propagators of the `OpenTelemetry` in `ChronicleOptions`, otherwise the global one. With W3C propagators, the kernel's spans join the application's trace. Of the caller's baggage, only a `cratis.correlation_id` that is a valid UUID is sent.

## Event source ids

The client never records event source ids on spans and has no mode setting. Correlate by `cratis.correlation_id`. Only a client older than 7.21.0 records the raw `chronicle.event_source_id`. While a host resolves such a client, choose the effective mode yourself:

- **Omitted.** Delete the attribute in the collector, for example with an `attributes` processor and a `delete` action on `chronicle.event_source_id`.
- **Hashed.** Overwrite the attribute when the span starts. The processor below uses the kernel's algorithm: HMAC-SHA256 over UTF-8, with the first 16 bytes written as 32 lowercase hex characters. With the same key as the kernel's `EventSourceIdHashKey` (see `references/chronicle-kernel-export.md`), its pseudonyms match the kernel's. The key needs at least 32 characters and should come from a secret store.
- **Raw.** This is what the older client does. Accept it only where the tracing backend may hold that data.

```kotlin
class EventSourceIdPseudonyms(hashKey: String) : SpanProcessor {
    private val key = SecretKeySpec(hashKey.toByteArray(), "HmacSHA256")
    private val eventSourceId = AttributeKey.stringKey("chronicle.event_source_id")

    override fun onStart(parentContext: Context, span: ReadWriteSpan) {
        val id = span.getAttribute(eventSourceId)
        if (!id.isNullOrEmpty()) span.setAttribute(eventSourceId, pseudonym(id))
    }

    override fun isStartRequired() = true
    override fun onEnd(span: ReadableSpan) = Unit
    override fun isEndRequired() = false

    private fun pseudonym(value: String): String =
        Mac.getInstance("HmacSHA256").apply { init(key) }.doFinal(value.toByteArray())
            .take(16).joinToString("") { "%02x".format(it) }
}
```

To register the processor in Spring Boot, declare it as a `SpanProcessor` bean. Without Spring, add it through the autoconfigure builder:

```kotlin
AutoConfiguredOpenTelemetrySdk.builder()
    .addTracerProviderCustomizer { tracing, _ -> tracing.addSpanProcessor(EventSourceIdPseudonyms(hashKey)) }
    .setResultAsGlobal()
    .build()
```

The mode covers span attributes only. Exception messages on Arc spans, on an older client's spans and in log lines can still contain ids, so scrub those in the collector.

## Own instrumentation

- **Around every reactor.** Put the code in an `IReactorMiddleware` (`io.cratis.chronicle.observation`), not in each reactor. Discovery applies every middleware. The reactor span is current when `beforeInvoke` starts:

  ```kotlin
  class ReactorEventTime : IReactorMiddleware {
      override suspend fun beforeInvoke(context: EventContext, event: Any) {
          Span.current().setAttribute("contoso.orders.reactor.occurred", context.occurred.toString())
      }

      override suspend fun afterInvoke(context: EventContext, event: Any) = Unit
  }
  ```

  `beforeInvoke` runs outermost-first and `afterInvoke` in reverse, whether the handler returned or threw. A handler can suspend and resume on another thread, and reactors can run concurrently, so keep per-invocation state out of fields and `ThreadLocal`s; the span already measures duration. A middleware that throws fails the event. Reducers have no middleware.
- **Suspending handlers.** The client's span follows the coroutine: it stays current across suspension and on another thread. Work launched in a separate scope loses it, so capture `Context.current()` first and pass `captured.asContextElement()` from `io.opentelemetry:opentelemetry-extension-kotlin` to that scope.
- **Application signals.** Use the application's own tracer scope (`openTelemetry.getTracer("Contoso.Orders")`) or Micrometer `Observation` names under the application's own prefix. Never use the `io.cratis` scope, `cratis.`, `arc.` or `chronicle.` names. Naming follows Naming application-authored signals in the skill.

## Verify

Run the host against a collector and send one `RegisterOrder` command that appends `OrderRegistered`. You are done when the backend shows all of the following:

- One trace holding Spring's HTTP server span, then `execute com.contoso.orders.RegisterOrder` with `arc.outcome=success`, then a `cratis.chronicle.client.event_sequence.append` span (`append_many` when the command commits a transaction) with `cratis.event_store.name` and `cratis.event_store.namespace`.
- A point on the `arc.command` timer with `arc.operation=execute` and `arc.outcome=success`.
- Log lines carrying the id from the `X-Correlation-ID` response header.

If something is missing:

| Symptom | Fix |
| --- | --- |
| Arc spans present, no Chronicle client spans | The client cannot see the SDK: do step 2 of Setup, or register the SDK globally before the first append |
| No `arc.*` spans or timers | Starter missing, no `ObservationRegistry` bean, `enabled=false`, or no tracing bridge or meter registry |
| The append span is a separate root | The append ran outside the handler's coroutine (for example in a separately launched scope); keep it in the handler or pass the context with `asContextElement()` |
| Kernel append span not in the trace | The kernel does not export, or the client's `OpenTelemetry` has no W3C propagator; see Trace propagation |
| No correlation id in logs | `%X{arc.correlation_id}` is not in the pattern, or `correlation-logging-enabled=false` |

## Gotchas

- `ChronicleOptions.copy` drops `readModelNamingPolicy`, `defaultGraphSinkTypeId`, `multiplexObservation`, `observerDeliveryScopes` and `appendOutcomeObservers`. Set `openTelemetry` in the constructor, or call `copy` before any `with…` call.
- Client spans created before the SDK is registered globally are lost; the client picks up the SDK once it is registered. Register first, or pass the instance in `ChronicleOptions`.
- Arc span names embed class names and query names. Group dashboards by tags and attributes, never by span name.
- Arc observations record thrown exceptions with message and stack; Chronicle client spans record only the exception class. Keep protected values out of exceptions, and filter Arc spans before storage when they can carry them.
- Without the observability starter, MDC holds the correlation id only on the servlet thread. A suspending handler that logs after it resumes has no id.
- The client writes connection problems to standard error with a `[Chronicle]` prefix, not to a logging framework. Collect the process's standard error.

## Not supported in this SDK

| Capability | Do this instead |
| --- | --- |
| One-call Cratis setup; composing with an existing setup | Setup above: Spring Boot tracing support, or the SDK autoconfigure module or Java agent |
| Health-check filtering | Drop health-route spans with Spring's observation configuration or in the collector |
| Cratis metric views, series limits and per-metric policies | Configure histograms and limits in the meter registry or the OpenTelemetry SDK views |
| Exception-details-in-logs switch | None; the client logs to standard error |
| `cratis.arc.*` span and metric names (`cratis.arc.command.duration`, `cratis.arc.command.outcomes` and others) | The `arc.*` observations, their timers and the `arc.outcome` tag |
| Query transport attribute | Tell `arc.query` from `arc.observable.query` by observation name |
| Observable query counters | `arc.observable.query.active` and the subscription and emission timers. `GET /.cratis/queries/health` (authenticated) returns a live snapshot, but it holds identities and addresses, so never export it |
| Validation and authorization span events | `arc.outcome` (`invalid`, `unauthorized`), with details in the command result |
| Read-protection counter; database client metrics | None from Cratis |
| Controller spans | Spring's HTTP server observation |
| Correlation id as a span attribute | Built in as `cratis.correlation_id` on Chronicle append and single-event observer spans; elsewhere, the baggage-copying processor in Correlation |
| Unit-of-work commit and rollback spans | The commit's `append_many` spans |
| Read-side operation spans (reads, tail, existence checks, redaction, listing) | Wrap the call in your own span when you need it |
| Client span naming mode | None; the names are fixed, see Chronicle client spans |
| Client metrics | Derive append rate and latency from the `cratis.chronicle.client.event_sequence.*` spans with the collector's span-metrics connector |
| Client event source id mode | See Event source ids |
| Client diagnostics logger | Standard error output. For observer failures, use `eventStore.failedPartitions.getFor(ReactorClass::class)` |
