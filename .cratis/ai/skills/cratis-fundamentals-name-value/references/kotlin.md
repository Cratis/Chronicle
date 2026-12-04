<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/kotlin.md -->
# Name a Kotlin scalar

In an Arc or Chronicle module, use the Fundamentals interface both SDKs consume. A type alias would leave the UUID interchangeable with other UUID values.

```kotlin
import io.cratis.fundamentals.concepts.ConceptAs
import java.util.UUID

data class AuthorId(private val id: UUID) : ConceptAs<UUID> {
    override fun value(): UUID = id
}
```

**Choose Chronicle's `io.cratis.chronicle.concepts.EventSourceId` when** the type declares the address of an event history. It is string-backed: implement `value(): String` and keep personal identifiers out of it.

Round-trip the containing command or event with the SDK's configured codec. The wire value should be a scalar and the restored property an `AuthorId`. If it becomes an object, check the interface import and that the test uses the host's mapper rather than a bare mapper.
