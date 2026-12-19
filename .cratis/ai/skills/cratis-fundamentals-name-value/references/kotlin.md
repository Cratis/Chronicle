<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/kotlin.md -->
# Generating values in Kotlin

## Contents

- Setup
- Generators
- Generation context
- Patterns and check digits
- Self-generating concept
- Generate in a command handler
- Guard a new event source
- Specs
- Secrets and causation
- Not supported in this SDK

`ProjectId`, `ProjectName`, `OrderId`, `RmaNumber` and the events are illustrative names. Declaring a concept and how it serializes belong to `cratis-fundamentals-concept`.

## Setup

`GenerateValue`, `GenerationContext`, `Checksum`, `ValueEncoding`, `Generatable` and `GeneratableInContext` live in `io.cratis.fundamentals.concepts` (artifact `io.cratis:fundamentals`). Arc exposes that artifact to every module that depends on it; declare it directly only in a module without Arc.

Every limit is enforced: a bad argument throws `IllegalArgumentException` with a message naming the limit, and nothing is clamped or silently changed.

## Generators

All are `@JvmStatic` functions on the `GenerateValue` object and use cryptographically secure randomness.

| Call | Returns |
| --- | --- |
| `uuid()` | `UUID` version 4. **Default for identities** |
| `uuidV7()`, `uuidV7(context)` | `UUID` version 7 |
| `ulid()`, `ulid(context)` | `String`, 26 uppercase Crockford base32 characters |
| `typeId(prefix)`, `typeId(prefix, context)` | `String`, `prefix_` plus 26 lowercase characters; an empty prefix returns the suffix alone |
| `nanoId()`, `nanoId(size)`, `nanoId(size, alphabet)`, `nanoId(alphabet = …)` | `String`; 21 characters from `A–Z a–z 0–9 _ -` by default |
| `bytes(count)`, `bytes(count, ValueEncoding.HEX)`, `bytes(count, ValueEncoding.BASE32)` | `String`; `BASE64_URL` by default; never padded; hex is lowercase, base32 is RFC 4648 uppercase |
| `integer(minimum, maximum)` | `Long`, inclusive and unbiased; the whole `Long` range is allowed |
| `pattern(pattern)`, `pattern(pattern, checksum)`, `pattern(pattern, context)`, `pattern(pattern, context, checksum)` | `String` (next section) |
| `hasValidChecksum(value, checksum)` | `Boolean` (next section) |

The forms without a context read `Instant.now()` at the call, so a spec cannot fix their time.

```kotlin
import io.cratis.fundamentals.concepts.GenerateValue
import io.cratis.fundamentals.concepts.ValueEncoding

val rowKey = GenerateValue.uuidV7()                     // index-friendly UUID
val shipmentRef = GenerateValue.typeId("shipment")      // shipment_ + 26 characters
val inviteCode = GenerateValue.nanoId(8, "23456789ABCDEFGHJKLMNPQRSTUVWXYZ") // no 0/O, 1/I
val apiKey = GenerateValue.bytes(32)                    // 43 URL-safe characters, 256 bits
val totpSeed = GenerateValue.bytes(20, ValueEncoding.BASE32) // 32 characters people can type
val ticket = GenerateValue.integer(100_000, 999_999)
```

Limits: TypeID prefix empty or at most 63 lowercase letters and underscores, starting and ending with a letter; NanoID size 1–256 and alphabet 2–256 distinct printable ASCII characters; `bytes` count 1–512; `integer` needs `minimum` ≤ `maximum`.

## Generation context

`GenerationContext(now: Instant, tenant: String = GenerationContext.DEFAULT_TENANT)`. `DEFAULT_TENANT` is the zero UUID as text. Two contexts are equal when both `now` and `tenant` are.

- The constructor rejects an instant outside the years 1–9999 UTC.
- `Instant.parse("0001-01-01T00:00:00Z")` counts as a missing time: every context form rejects it.
- `uuidV7`, `ulid` and `typeId` also reject a time before the Unix epoch; a pattern accepts it.
- The built-in generators read only `now`. `tenant` is for your own factories.
- Build one context per operation and pass it to every factory, so every value made in that operation carries the same instant.

## Patterns and check digits

The pattern language is the one in the skill's capability catalog. `Checksum` is `NONE` (default), `LUHN`, `MOD11` or `MOD97`; the check digits are appended after the sampled payload.

```kotlin
import io.cratis.fundamentals.concepts.Checksum
import io.cratis.fundamentals.concepts.GenerateValue
import io.cratis.fundamentals.concepts.GenerationContext
import java.time.Instant

val context = GenerationContext(Instant.parse("2025-03-14T09:30:00Z"))
val rma = GenerateValue.pattern("RMA-{yyyy}{MM}-#{6}", context, Checksum.MOD97)
// "RMA-202503-", 6 random digits, then 2 check digits

Checksum.hasValidChecksum(rma, Checksum.MOD97)          // true; same as GenerateValue.hasValidChecksum
```

- A date segment without a context throws; the pattern never reads today's date by itself.
- Write a backslash escape as `\\` in an ordinary string, or use a raw string: `"""LOT-\##{4}"""` gives a literal `#` and four digits. A `$` before a letter or `{` in an ordinary string is a Kotlin template, not pattern text.
- `hasValidChecksum` returns `false` for a value shorter than the check width, with a non-digit suffix or with characters outside printable ASCII. Passing `Checksum.NONE` throws.
- A pattern whose every payload has a `MOD11` check of 10 throws instead of returning a value.

## Self-generating concept

Mark the concept with `Generatable<Self>` or `GeneratableInContext<Self>` and give its companion a `@JvmStatic` `create()` or `create(context: GenerationContext)`. The markers have no members: the JVM cannot require a static factory, and nothing in the Kotlin SDKs calls `create` for you. They state the convention; callers call the factory.

```kotlin
import io.cratis.fundamentals.concepts.Checksum
import io.cratis.fundamentals.concepts.ConceptAs
import io.cratis.fundamentals.concepts.Generatable
import io.cratis.fundamentals.concepts.GeneratableInContext
import io.cratis.fundamentals.concepts.GenerateValue
import io.cratis.fundamentals.concepts.GenerationContext
import java.util.UUID

data class ProjectId(private val id: UUID) : ConceptAs<UUID>, Generatable<ProjectId> {
    override fun value(): UUID = id

    companion object {
        @JvmStatic
        fun create(): ProjectId = ProjectId(GenerateValue.uuid())
    }
}

data class RmaNumber(private val text: String) : ConceptAs<String>, GeneratableInContext<RmaNumber> {
    override fun value(): String = text

    companion object {
        @JvmStatic
        fun create(context: GenerationContext): RmaNumber =
            RmaNumber(GenerateValue.pattern("RMA-{yyyy}{MM}-#{6}", context, Checksum.MOD97))
    }
}
```

`@JvmStatic` lets Java callers write `ProjectId.create()`. A concept may implement both markers; call the factory you need.

## Generate in a command handler

Leave the generated value out of the command, call the factory in `handle`, and return the value as the response. The request contract and the generated client then have no field for it. A new identity is not a command key yet, so route the event to it with `EventForEventSourceId`; Arc appends that and sends the remaining value to the client.

```kotlin
import io.cratis.arc.artifacts.Command
import io.cratis.chronicle.eventSequences.EventForEventSourceId
import io.cratis.chronicle.events.EventType

@EventType
data class ProjectCreated(val name: ProjectName)

@Command
data class CreateProject(val name: ProjectName) {
    fun handle(): Pair<ProjectId, EventForEventSourceId> {
        val id = ProjectId.create()
        return id to EventForEventSourceId(id.value().toString(), ProjectCreated(name))
    }
}
```

For a value that needs the operation's time, take a `java.time.Clock` as a handler parameter (unannotated parameters resolve from Spring, so register `@Bean fun clock(): Clock = Clock.systemUTC()`) and build one context from it:

```kotlin
import io.cratis.arc.artifacts.Command
import io.cratis.arc.artifacts.CommandKey
import io.cratis.chronicle.events.EventType
import io.cratis.fundamentals.concepts.GenerationContext
import java.time.Clock

@EventType
data class ReturnRegistered(val rma: RmaNumber)

@Command
data class RegisterReturn(@CommandKey val orderId: OrderId) {
    fun handle(clock: Clock): Pair<RmaNumber, ReturnRegistered> {
        val rma = RmaNumber.create(GenerationContext(clock.instant()))
        return rma to ReturnRegistered(rma)
    }
}
```

Arc does not pass the command's tenant to a handler, so this context carries the default tenant; that is correct for every built-in generator. Command declaration and response shapes are covered in `cratis-arc-declare-command`.

## Guard a new event source

Nothing checks automatically that a new identity has no history. To require it, return the events with a scope that expects no matching event for that source. Use it whenever the generated value is the event source and has few random bits (a pattern, a short code, an integer), or whenever a create must never extend existing history:

```kotlin
import io.cratis.arc.chronicle.EventsWithConcurrencyScopes
import io.cratis.arc.chronicle.eventsWithConcurrencyScopes

fun handle(): Pair<ProjectId, EventsWithConcurrencyScopes> {
    val id = ProjectId.create()
    val source = id.value().toString()
    return id to eventsWithConcurrencyScopes {
        event(source, ProjectCreated(name))
        concurrencyScope(source) {
            withEventSourceId()
            withExpectsNoMatchingEvent()
        }
    }
}
```

- If the source has history in any stream, the command fails with a `concurrencyViolation` validation result and nothing is appended. Recover with a new invocation, which generates a new value.
- The builder rejects a blank source, a second different scope for the same source and a batch without events.
- For a short or patterned code, alternatively keep a random UUID as the event source and record the code on the event under a Chronicle unique constraint (`cratis-chronicle-constrain-append`).

## Specs

Arc has no pin for generated values: read the value from the response and assert that the event went to it. Fix time by adding a fixed `Clock` service. `CommandScenario` itself is covered in `cratis-arc-testing-kotlin`.

```kotlin
import io.cratis.arc.chronicle.chronicle
import io.cratis.arc.testing.CommandScenario
import io.cratis.fundamentals.concepts.Checksum
import java.time.Clock
import java.time.Instant
import java.time.ZoneOffset
import java.util.UUID
import kotlinx.coroutines.runBlocking
import kotlin.test.assertTrue
import org.junit.jupiter.api.Test

// module is the project's generated ArcArtifactModule
@Test
fun `creates the project under the returned identity`() = runBlocking {
    val scenario = CommandScenario(module, CreateProject::class.java)

    val result = scenario.execute(CreateProject(ProjectName("Apollo")))

    val id = result.shouldSucceed().shouldHaveResponse(ProjectId::class.java)
    scenario.chronicle().shouldHaveAppendedEvent<ProjectCreated>(id.value().toString())
}

@Test
fun `issues a dated return number with valid check digits`() = runBlocking {
    val scenario = CommandScenario(module, RegisterReturn::class.java)
        .addService(Clock.fixed(Instant.parse("2025-03-14T09:30:00Z"), ZoneOffset.UTC))

    val rma = scenario.execute(RegisterReturn(OrderId(UUID.randomUUID())))
        .shouldSucceed().shouldHaveResponse(RmaNumber::class.java).value()

    assertTrue(Regex("RMA-202503-\\d{8}").matches(rma))
    assertTrue(Checksum.hasValidChecksum(rma, Checksum.MOD97))
}
```

To test a context factory alone, call it with `GenerationContext(Instant.parse(…))` and assert the same format.

## Secrets and causation

Arc's Chronicle integration records only the command type and the command key in the causation of appended events, never other command values. No not-audited marker exists or is needed; never make a secret the `@CommandKey`. Event payloads, responses and logs still show whatever you put in them: keep a token out of events and store only its digest.

## Not supported in this SDK

- **Name-based UUID (v5).** `UUID.nameUUIDFromBytes` makes version 3 (MD5), not version 5. When the value must equal the one other Cratis services derive, compute RFC 9562 version 5 from well-formed text:

  ```kotlin
  import java.nio.ByteBuffer
  import java.security.MessageDigest
  import java.util.UUID

  fun uuidV5(namespace: UUID, name: String): UUID {
      val hash = MessageDigest.getInstance("SHA-1").run {
          update(ByteBuffer.allocate(16).putLong(namespace.mostSignificantBits).putLong(namespace.leastSignificantBits).array())
          digest(name.toByteArray(Charsets.UTF_8))
      }
      hash[6] = ((hash[6].toInt() and 0x0f) or 0x50).toByte()
      hash[8] = ((hash[8].toInt() and 0x3f) or 0x80).toByte()
      val buffer = ByteBuffer.wrap(hash, 0, 16)
      return UUID(buffer.long, buffer.long)
  }
  ```

- **SHA-256 digest.** Use `java.util.HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(text.toByteArray(Charsets.UTF_8)))`: 64 lowercase hex characters.
- **Server-generated handler parameters** (generated-value marking, freshness, captured values on the command context and their failure results). Call the factory in `handle` as above. Nothing guards a new event source automatically; return an explicit no-matching-event scope as in Guard a new event source.
- **Spec controls for generated values** (pin by name, allow generation, scenario clock and tenant for generation). Read the value from the response and inject a fixed `Clock`.
- **Not-audited marker.** Not needed; see Secrets and causation.
