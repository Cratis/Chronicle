<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/kotlin.md -->
# Concepts in Kotlin

## Contents

- Declare
- Build from a raw value
- Event-source identity
- How it travels
- Validation
- Protected values
- More Fundamentals types
- Gaps

## Declare

A concept is a `data class` implementing `ConceptAs<T>` from `io.cratis.fundamentals.concepts`, with one constructor value and `value()` returning it. Validate the value in `init` so an invalid concept cannot exist.

```kotlin
import io.cratis.fundamentals.concepts.ConceptAs

data class CustomerName(private val name: String) : ConceptAs<String> {
    init { require(name.isNotBlank()) { "A customer needs a name." } }
    override fun value(): String = name
}
```

- Keep one public single-value constructor; the Arc mapper reconstructs the concept through it.
- Import `io.cratis.fundamentals.concepts.value` to read `concept.value` instead of `concept.value()`.
- Prefer a `data class` to a `@JvmInline value class` when Java code touches the type; the value class's mangled signatures are awkward from Java.
- `io.cratis.arc.concepts.ConceptAs` and `io.cratis.chronicle.concepts.ConceptAs` are deprecated aliases; implement the Fundamentals interface.
- `value()` is the only member the interface requires. Equality, hashing, validation and text form are yours: a `data class` gives value equality, and you override `toString()` when logs and keys should show the bare value.
- Arc already exposes the `io.cratis:fundamentals` artifact; declare it yourself only in a module without Arc.

## Build from a raw value

Call the constructor when the type is known at compile time. When only the `Class` is known (a generic mapper, a converter), use the factory: it converts the raw value and runs your constructor, so validation still applies.

```kotlin
import io.cratis.fundamentals.concepts.ConceptFactory

val name = ConceptFactory.create(CustomerName::class.java, "Contoso")
```

| Call (`io.cratis.fundamentals.concepts`) | Gives |
| --- | --- |
| `ConceptAs.isConcept(type)` | `true` for a class implementing `ConceptAs`; `false` for `ConceptAs` itself. |
| `ConceptAs.valueTypeOf(type)` | The wrapped `Class`, such as `String::class.java`. |
| `ConceptFactory.create(type, value)` | A concept of `type` built from `value`. |
| `ConceptDescriptor.of(type)` | A cached descriptor with `conceptType`, `valueType`, `create(value)` and `valueOf(concept)`. Use it on a hot path. |

The factory builds the concept through the first shape it finds:

1. the canonical constructor of a one-component Java record;
2. a public static `of(value)` returning exactly the concept class (in Kotlin a `@JvmStatic` companion function);
3. a public single-argument constructor.

Arc's own mapper uses only a public single-value constructor, so keep that constructor public in an application.

| Wrapped type | Raw values accepted besides the type itself |
| --- | --- |
| `String` | Anything, through `toString()`; a `BigDecimal` in plain notation. |
| `UUID` | Canonical text, or 16 bytes in the .NET `Guid` byte order. |
| `Int`, `Long`, `Short`, `Byte` | A number or numeric text. A fraction or an overflow is rejected, never rounded. |
| `Double`, `Float`, `BigDecimal` | A number or numeric text. |
| `Boolean` | The text `true` or `false`, in any casing. |
| `LocalDate`, `LocalTime`, `OffsetDateTime` | ISO-8601 text. |
| Any other type | Only a value already of that type. |

Another concept passed as the raw value is unwrapped one level first.

| Failure | Thrown |
| --- | --- |
| The raw value cannot be converted | `IllegalArgumentException` naming the value's class, the wrapped type and the concept, with the cause attached. |
| The class is not a concept, or has none of the three shapes | `IllegalArgumentException` |
| Your constructor or `of` rejects the value | Your own exception, unwrapped. |

## Event-source identity

The event source id is a string. Implement `EventSourceId` from `io.cratis.chronicle.concepts` (a `ConceptAs<String>`) for the identity of an event history; the `append`, `appendMany` and related extension functions in `io.cratis.chronicle.concepts` take any `ConceptAs<String>`.

```kotlin
import io.cratis.chronicle.concepts.EventSourceId

data class CustomerId(private val id: String) : EventSourceId {
    override fun value(): String = id
}
```

## How it travels

| Surface | Behavior |
| --- | --- |
| JSON (Jackson in an Arc host) | Arc's Jackson module writes a concept as its scalar and reads it back through the single-value constructor. |
| Query arguments | Arc converts the raw value to the declared concept parameter. |
| Chronicle events, read models, reducer state | One serializer writes the bare value; the event schema is the scalar's schema, so adopting a concept on an existing property changes no stored event. |
| Command keys | Arc's Chronicle integration accepts a key that is a concept wrapping `String`, `UUID` or a number. |
| Generated TypeScript proxies and OpenAPI | The concept is erased to the mapped type of its value; no wrapper class is emitted. |
| Spring Data JPA | Not automatic: write one `@Converter(autoApply = false)` `AttributeConverter<Concept, Scalar>` per concept and apply it with `@Convert`; map an identifier as a one-column `@Embeddable` with `@EmbeddedId`. |
| Spring Data MongoDB | Not automatic: register one `@WritingConverter` and one `@ReadingConverter` per concept in the single `MongoCustomConversions.create` configuration. |
| JSON with a mapper you own, outside Arc and Chronicle | The optional `io.cratis:fundamentals-jackson` artifact: see [Standalone JSON](kotlin-json.md). Never add its modules to Arc's mapper. |

```kotlin
@Converter(autoApply = false)
class CustomerNameConverter : AttributeConverter<CustomerName, String> {
    override fun convertToDatabaseColumn(attribute: CustomerName?): String? = attribute?.value()
    override fun convertToEntityAttribute(dbData: String?): CustomerName? = dbData?.let(::CustomerName)
}
```

## Validation

A shared rule is a Spring `@Component` implementing `FundamentalsConceptValidator<T>` (`io.cratis.arc.validation`, with `ValidationResult` from `io.cratis.arc.results`); Arc runs it wherever the concept appears in a command or query, and merges it with rules on the owning property.

```kotlin
@Component
class CustomerNameValidator : FundamentalsConceptValidator<CustomerName> {
    override val conceptType: Class<CustomerName> = CustomerName::class.java

    override fun validate(concept: CustomerName): List<ValidationResult> =
        if (concept.value().length > 100) listOf(ValidationResult.error("The name is too long.")) else emptyList()
}
```

To skip concept validators for one direct member of one exact owner type, register a Spring bean of `ConceptValidationExclusion(RegisterCustomer::class.java, "name")` (`io.cratis.arc.validation`). The member must be public and typed as a concept; other rules on the owner still run.

## Protected values

Annotate the concept with `@Pii(description = "...")` from `io.cratis.chronicle.compliance`; every event property of that type is personal data. Never mark an `EventSourceId` concept as personal data. An operational secret takes `@Encrypted` (`io.cratis.chronicle.confidentiality`), optionally with `scope = EncryptionScope.Namespace` or `EncryptionScope.Global`; never combine it with `@Pii` or put it on an `EventSourceId`.

## More Fundamentals types

The same artifact holds correlation ids, result types, name casing, storage naming policies and geospatial values: see [Other Fundamentals types](kotlin-primitives.md).

Correlation id: `CorrelationIdContext` in `io.cratis.fundamentals.execution`; share `CorrelationIdContext.shared()`, which Chronicle reads, and see [Correlation id](./kotlin-primitives.md#correlation-id) for binding it.

## Gaps

- No implicit conversion; construct and call `value()` explicitly.
- JPA and Spring Data MongoDB need a converter per concept, as above.
- The event-source concept wraps a `String`; hold a UUID identity as its string form.
