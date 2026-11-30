<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/java.md -->
# Give a UUID a Java domain name

Use a Java record for an identity, not a plain UUID parameter on every operation. In an Arc or Chronicle module, implement the Fundamentals interface both SDKs consume. The record accessor implements the interface:

```java
import io.cratis.fundamentals.concepts.ConceptAs;
import java.util.UUID;

public record AuthorId(UUID value) implements ConceptAs<UUID> {}
```

**Choose Chronicle's `io.cratis.chronicle.concepts.EventSourceId` when** declaring the address of an event history: use a `String` record component named `value` and a non-personal identifier.

Round-trip the value through the host codec. Compare the restored record; the wire value must be a scalar. If it gains a nested `value` property, check the interface import and the mapper registration.
