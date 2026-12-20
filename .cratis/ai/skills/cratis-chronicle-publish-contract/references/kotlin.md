<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/kotlin.md -->
# Subscribe to a public contract from Kotlin

Use the `io.cratis:chronicle` client in the destination application. Names below are illustrative. Have the producer register `ParcelCleared` as public in `dispatch` and publish it to that store's outbox. Give the Kotlin consumer the same event type ID, generation and JSON shape; a matching class name alone does not establish a route.

```kotlin
import io.cratis.chronicle.ChronicleClient
import io.cratis.chronicle.ChronicleOptions
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.eventSequences.EventSequenceId
import io.cratis.chronicle.eventSequences.EventSequenceNumber

@EventType(id = "ParcelCleared")
data class ParcelCleared(val checkpoint: String)
```

`@EventType` defaults to the class's simple name, generation 1 and `tombstone = false`. Use a stable explicit ID to survive a class rename. Include the class in the client's artifact discovery scope.

## Register the destination route

Use a long-lived client. In a coroutine at startup, with both stores using the same namespace:

```kotlin
val client = ChronicleClient(ChronicleOptions.fromConnectionString(connectionString))
val destination = client.getEventStore("tracking", "operations")
destination.awaitRegistration() // automatic artifact registration is on by default
val subscriptions = destination.eventStoreSubscriptions
subscriptions.subscribe("cleared-parcels", "dispatch") { filter ->
    filter.withEventType(ParcelCleared::class)
}
val route = subscriptions.getAll().single { it.identifier == "cleared-parcels" }
check(route.sourceEventStore == "dispatch")
check(route.eventTypesList.map { it.id } == listOf("ParcelCleared"))
```

Call `withEventType` for each selected class. An unannotated class is silently ignored. If **no** selections remain (including an empty lambda), the client sends all its registered event types, not a future wildcard. Registering the same ID updates the destination's definition; inspecting it verifies configuration, not delivery. On intentional teardown call `subscriptions.unsubscribe("cleared-parcels")`; removal does not clear history.

## Verify delivery and handling

In a disposable namespace, publish one clearance for `parcel-42`. Poll the following read with a bounded timeout. Do not filter by type when checking that private inspection details did not cross the boundary:

```kotlin
val inbox = destination.getEventSequence(EventSequenceId("inbox-dispatch"))
val rows = inbox.getFromSequenceNumber(EventSequenceNumber.first, eventSourceId = "parcel-42")
val clearance = rows.single { it.context.eventType.id.value == "ParcelCleared" }
check(rows.none { it.context.eventType.id.value == "ParcelInspected" })
```

Decode `clearance.content` (JSON) and check the approved checkpoint and fields. On the destination reactor, reducer or projection use `@io.cratis.chronicle.observation.EventSequence("inbox-dispatch")` to select the input. This does not create the subscription. Verify the observer's effect separately and tolerate repeated deliveries.

## Select the producer sequence

Only if the producer has already verified **public** registration in the source store, Kotlin can address its outbox directly. Given the configured source store handle `source`:

```kotlin
val outbox = source.getEventSequence(EventSequenceId("outbox"))
val result = outbox.append("parcel-42", ParcelCleared("north-gate"))
check(result.isSuccess)
```

A successful append is not proof of public registration. Keep private inspections in `source.eventLog`; two separate appends are not atomic. Do not blindly repeat an ordinary append after a timeout.

## Other outward integrations

To have the kernel deliver events to an HTTP receiver (webhook), register an external service it may call, or declare a capture that turns external data into events, read [webhooks, external services and captures](kotlin-integrations.md).

## Not supported in this SDK

- **Public/private or source-origin declarations:** have the owning producer register public eligibility with a capable SDK. Do not substitute an unspecified Kotlin registration for that declaration.
- **Origin-inferred forwarding, observer source-store override or discoverable subscription definitions:** register the named route explicitly and select its inbox on each consumer observer.
- **Selection by raw ID, named-tag or audience subscription filters, or pinned generation delivery:** use annotated classes for compatible delivery. If isolation or a fixed generation is required, provision the route with a capable client; do not replace it at Kotlin startup or treat handler filtering as isolation.
- **Event-target projection/reducer publication and output sequence override:** use a capable producer for kernel-managed state-change publication. Selecting an observer sequence only changes its input.
- **Keyed ordinary outbox append:** use a producer supporting keyed publication when identical retries must be deduplicated; import idempotency is not an ordinary append option.
