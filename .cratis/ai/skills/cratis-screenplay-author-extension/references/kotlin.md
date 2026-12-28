<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/kotlin.md -->
# Kotlin extension backend

## Contents

- Setup
- Backend API
- Example
- Testing
- Not supported in this SDK

## Setup

- Artifact `io.cratis.stage:stage-extensions`, package `io.cratis.stage.extensions`, JVM 17. It is not in a Maven repository: depend on a local clone of the Stage repository through a Gradle composite build (`includeBuild` of its Kotlin SDK folder in `settings.gradle.kts`, then `implementation("io.cratis.stage:stage-extensions")`). The scaffold's scripts do this from `CRATIS_STAGE_SDK`.
- Scaffold with `cratis extension new --backend kotlin`. The contract declares `backend runtime jvm <version> assembly "backend/<Name>.jar"`.

## Backend API

- `Extension.create(name, version)` returns a chainable builder:
  - `.ability(name, EffectClass.Safe|Idempotent|Once, outcomes, contractMajor) { call -> ... }`: the trailing handler is `suspend (AbilityContext) -> AbilityOutcome`; `outcomes` is a `List<String>`.
  - `.trigger(name)`, `.setting(name, required)`, `.secret(name, required)`.
  - `.http(prefix) { call -> HttpReply(...) }`: the handler is `suspend (HttpCall) -> HttpReply`.
  - `.listen(port, host)` returns a gRPC `Server`; call `.start()` and `.awaitTermination()`.
- `AbilityContext`: `tenant`, `system`, `invocationId`, `idempotencyKey`, `attempt`, `deadline` (`Instant?`), `causation`, `traceparent`, `input` (JSON string), `host`.
- `AbilityOutcome.Returned(output, outcome)`, `AbilityOutcome.Accepted`, `AbilityOutcome.NotSent(reason)`, `AbilityOutcome.Failed(reason, effectRuledOut)`. A thrown exception (other than cancellation) becomes failed with the effect not ruled out.
- `HostServices` (`call.host`), all `suspend`:
  - `setting(name)` / `secret(name)` → `String?`, `null` when not set. Reading a secret through `setting`, a setting through `secret`, or an undeclared name throws `HostServiceException`.
  - `trigger(trigger, payloadJson, deduplicationKey)` → `TriggerResult` (`status` is `Raised`, `UnknownTrigger`, `NotRouted` or `Refused`; `detail`; `raised`). The key defaults to the invocation's idempotency key.
  - `answer(outlet, payloadJson, invocationId)` → status string (`Answered`, `UnknownInvocation`, `NotWaiting`, `Forbidden`, `UnknownOutlet`).
  - `log(Level.Trace|Debug|Information|Warning|Error|Critical, message, attributes)`; `counter(name, value, attributes)`; `histogram(name, value, unit, attributes)`.
- `HttpCall`: `method`, `path`, `query`, `headers` (`Map<String, List<String>>`), `body` (`ByteArray`). `HttpReply(status, body, headers)`. A thrown exception answers `500`.

## Example

Names are illustrative.

```kotlin
import io.cratis.stage.extensions.AbilityOutcome
import io.cratis.stage.extensions.EffectClass
import io.cratis.stage.extensions.Extension

fun main() {
    val listen = System.getenv("STAGE_EXTENSION_LISTEN") ?: "0.0.0.0:50051"

    val server = Extension.create("ParcelCarrier", "1.0.0")
        .setting("region", required = true)
        .secret("apiKey", required = true)
        .ability("BookPickup", EffectClass.Idempotent, outcomes = listOf("NoCapacity")) { call ->
            val apiKey = call.host.secret("apiKey") ?: return@ability AbilityOutcome.NotSent("No carrier API key is set.")
            // Carrier stands for your client of the outside system; pass the idempotency key so a retry cannot book twice.
            val trackingNumber = Carrier.tryBook(apiKey, call.input, call.idempotencyKey)
            if (trackingNumber != null) AbilityOutcome.Returned("""{"trackingNumber":"$trackingNumber"}""")
            else AbilityOutcome.Returned(outcome = "NoCapacity")
        }
        .listen(listen.substringAfterLast(':').toInt(), listen.substringBeforeLast(':'))
        .start()

    server.awaitTermination()
}
```

## Testing

Keep each ability's logic in a plain class that takes the input and setting values, and test it directly; the handler only reads host services and maps the result to an outcome. Run `bash scripts/test.sh`.

## Not supported in this SDK

- Correlation key on `trigger`: a trigger raised from this SDK resumes no waiting workflow run. Use a C# backend when an ability call must resume one. No SDK's HTTP route handler can raise a trigger.
- Webhook signature helper: verify with `javax.crypto.Mac` (`HmacSHA256`) over the raw body and compare with `MessageDigest.isEqual`.
- Delivery identity and attempt on `HttpCall`: deduplicate on the provider's own event id from the payload.
