<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/kotlin-integrations.md -->
# Kotlin: webhooks, external services and captures

## Contents

- Deliver events to an HTTP receiver (webhook)
- Describe an external service
- Declare a capture (edge case)

These definitions tell the **kernel** to call out or poll; nothing runs in your process. They are **store-wide**: every namespace handle of a store sees the same definitions. Names below are illustrative.

## Deliver events to an HTTP receiver (webhook)

Default: declare a discoverable class. Automatic registration sends it on connect, after event types and projections.

```kotlin
import io.cratis.chronicle.webhooks.IWebhookDefiner
import io.cratis.chronicle.webhooks.IWebhookDefinitionBuilder
import io.cratis.chronicle.webhooks.Webhook

@Webhook(id = "billing-feed", targetUrl = "https://billing.example.com/hooks/parcels")
class BillingFeed : IWebhookDefiner {
    override fun define(builder: IWebhookDefinitionBuilder) {
        builder.withEventType(ParcelDispatched::class)
            .withBearerToken(System.getenv("BILLING_HOOK_TOKEN"))
    }
}
```

`@Webhook` is required: `targetUrl` is mandatory and `id` defaults to the class's simple name. A definer without the annotation is **silently skipped**. When the URL is only known at runtime, register inline instead:

```kotlin
store.webhooks.register("billing-feed", targetUrl) { it.withEventType(ParcelDispatched::class) }
```

| Builder call | Default | Effect |
| --- | --- | --- |
| `withEventType(Event::class)` | none selected | Deliver this event type; repeat per type. A class without `@EventType` is silently ignored |
| `onEventSequence(EventSequenceId("…"))` | the event log | Observe another sequence |
| `notReplayable()` | replayable | The kernel must not redeliver history on replay |
| `notActive()` | active | Register the definition without delivering |
| `withHeader(key, value)` | none | Add a request header; the same key replaces |
| `withBasicAuth(user, password)`, `withBearerToken(token)`, `withOAuth(authority, clientId, clientSecret[, scope])` | no authorization | Outbound authorization; the last one given wins |

- `store.webhooks.register(BillingFeed())` sends annotated definer instances explicitly (use with automatic registration off). Re-registering an ID replaces its definition.
- `store.webhooks.getAll()` lists definitions (`identifier`, `eventSequenceId`, `eventTypesList`, `target.url`, `target.headersMap`, `isActive`, `isReplayable`); `remove(id)` deletes one. Credentials are not returned, so never re-register a read-back definition as an update.
- Registration proves nothing about delivery. Send one disposable event and check the receiver's own record; the receiver must be idempotent.
- Always select event types explicitly. Read secrets from configuration, never from source.

## Describe an external service

An external service names an HTTP or gRPC (`grpc(url)`, server reflection enabled) endpoint or database the kernel itself contacts, for example as a capture source. The name is also its identifier. Register it at startup, before anything that refers to it:

```kotlin
store.externalServices.register("CarrierApi") {
    it.http("https://carrier.example.com/api").withBearerToken(token)
}
```

| Builder call | Use |
| --- | --- |
| `http(url)` | HTTP endpoint; combine with `withHeader`, `withBasicAuth`, `withBearerToken`, `withOAuth` (last authorization wins) |
| `postgreSql(host, database, username, password, port = 0)`, `msSql(…)` | Database endpoint; port `0` selects the provider default |
| `withOption(key, value)` | Extra database provider setting, for example `"Encrypt"` to `"true"` |

Only the last endpoint kind given is kept; HTTP headers and authorization do not apply to a database. Registration does not test connectivity. The client can register only; it cannot list or remove external services.

## Declare a capture (edge case)

A capture is a kernel-run job that turns changes in external data into events. Implement `ICapture`; discovery saves it on connect and starts it, after reactors and reducers are registered:

```kotlin
import io.cratis.chronicle.captures.ICapture

class CarrierShipments : ICapture {
    override val id = "7b0c9a52-3e4d-4f6a-9c1b-2d5e8f7a6b10"
    override val declaration = """
        capture CarrierShipments
          source api
            api CarrierApi
            route /shipments
            poll 5m
          key id
          append ShipmentReported
            when status
            trackingNumber = $.tracking
            status = $.status
    """.trimIndent()
}
```

The declaration is parsed and run by the kernel. It needs exactly one `source` block and one `key` directive, and every `append` block needs a `when` clause. `api` names a registered external service; `route` is appended to its URL; `poll` sets the interval. Override `startOnRegistration` to `false` to save the capture but leave starting to an operator.

The capture `id` must be a **UUID string** and stay stable: the client parses it and any other text fails with `IllegalArgumentException`; a changed ID creates a second capture. The readable name comes from the `capture <Name>` line.

Calls throw `ChronicleCommandRejected` when the kernel refuses the operation or the caller is not authorized. A declaration rejected during automatic registration is **written to standard error and does not fail registration**; check `store.captures.getAll()` when a capture must be running. For declarations known only at runtime use the service:

```kotlin
when (val result = store.captures.save(captureId, declaration)) {
    is CaptureDeclarationResult.Accepted -> store.captures.start(result.capture.id)
    is CaptureDeclarationResult.Rejected -> report(result.messages)
}
```

| `store.captures` | Does |
| --- | --- |
| `validate(declaration)` | Checks without saving; returns `CaptureValidationMessage` (`message`, `line`, `column`) |
| `save(id, declaration)` | Saves, replacing that ID; returns `Accepted(capture, messages)` or `Rejected(messages)`. **Saving does not start it** |
| `start(id)` | Starts appending; a non-empty message list means it did not start |
| `stop(id)` / `delete(id)` | Stops (stays saved) / removes |
| `getAll()` / `observeAll()` | Snapshot / `Flow` re-emitted on change of `Capture` (`id`, `name`, `declaration`, `status`, `isStarted`) |

Decide on `result.isSuccess` or the result type, not on whether messages exist: an accepted declaration can carry messages. Stopping or deleting a capture never removes events it already appended.
