<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/kotlin-json.md -->
# Standalone JSON in Kotlin

## Contents

- When to use it
- Setup
- Concept wire format
- Module catalog
- Polymorphic types
- Geospatial values
- Failures

`CustomerName`, `Shape` and `Circle` are illustrative names.

## When to use it

Use these modules only on a Jackson mapper your own code builds: a worker, a tool, an integration client, a spec. Arc serializes concepts, enums, time and polymorphic types itself, through its own registry rather than the `DerivedTypes` registry below. Chronicle serializes concepts, enums, time and geospatial values itself, but has no polymorphic support: an event or read-model member declared as an interface or base class does not round-trip as its concrete type, so declare such members with concrete types.

- Never add `ConceptsModule`, `DerivedTypesModule` or `EnumModule` to Arc's mapper, and do not let module auto-discovery add them. For a mapper that must match Arc's wire, follow `cratis-arc-generate-proxies` (where installed).
- Chronicle events and read models never pass through your mapper.

## Setup

Add the artifact `io.cratis:fundamentals-jackson`. It brings `io.cratis:fundamentals` and Jackson databind (the `tools.jackson` packages) with it. All types below are in `io.cratis.fundamentals.jackson` unless stated.

```kotlin
import io.cratis.fundamentals.jackson.ConceptsModule
import tools.jackson.databind.json.JsonMapper

val mapper = JsonMapper.builder().addModule(ConceptsModule()).build()
val json = mapper.writeValueAsString(CustomerName("Contoso"))   // "Contoso"
val name = mapper.readValue(json, CustomerName::class.java)
```

Register each module explicitly. `ConceptsModule` is the only one `JsonMapper.builder().findAndAddModules()` discovers; every other module is opt-in.

## Concept wire format

A concept is written as its bare value and read back through the concept's own construction, so its validation runs on read.

| Wrapped type | JSON |
| --- | --- |
| `String` | String. |
| `UUID` | Canonical lowercase string. |
| `Int`, `Long`, `Short`, `Byte`, `Double`, `Float`, `BigDecimal` | Number; `BigDecimal` in plain notation. |
| `Boolean` | `true` or `false`. |
| `LocalDate` | `yyyy-MM-dd`. |
| `LocalTime` | `HH:mm:ss.fffffff`: always seven fraction digits, finer precision truncated. |
| `OffsetDateTime` | ISO-8601 with seconds and a numeric offset (`+00:00`, never `Z`); a read accepts `Z` and keeps the offset. |
| Anything else | Whatever the mapper does for that type. |

- JSON `null` reads as `null`; a list of concepts is a list of bare values, `null` elements kept.
- Construction order: the canonical constructor of a one-component Java record, then a public static `of(value)`, then a public single-argument constructor. A private constructor with a public `@JvmStatic` companion `of(value)` works. The Jackson Kotlin module is not needed for concepts.
- A concept used as a map key is written as the value's text. `ConceptsModule(ConceptKeyFormat.EMBEDDED_JSON)` writes the key as compact JSON instead, as the .NET serializer does for dictionaries (a string key then carries its quotes), and still reads plain keys. Module discovery always uses the plain form.
- Payloads shared with .NET are not identical. A JVM `Byte` holds -128 to 127, a .NET `byte` 0 to 255. Whole floating-point numbers keep `.0`. An `OffsetDateTime` keeps up to nine fraction digits where .NET keeps seven, while `LocalTime` and `TimeSpanModule` `Duration` values are truncated to 100 ns on write. Quotes inside an embedded-JSON key are escaped as `\"` where .NET usually writes `\u0022`. Never compare shared payloads as raw text or as parsed JSON trees: decode both sides into values, embedded-JSON keys included, and compare those under the agreed contract.

## Module catalog

| Type | Add it when | Behavior |
| --- | --- | --- |
| `ConceptsModule` | Always, for concepts. **Default** | Above. |
| `TemporalModule` | Plain `LocalDate` and `LocalTime` properties must match the .NET date-only and time-only wire. | Writes `yyyy-MM-dd` and `HH:mm:ss.fffffff`; reads ISO dates, date-times (the date part) and ISO times. |
| `EnumModule` | Enums must travel as numbers. | Writes the ordinal. Reads an ordinal, numeric text, a name in any casing, `@JsonProperty`, `@JsonAlias` or `toString()` text; an undefined value fails. Enum map keys stay names. Matches a .NET enum only when it is numbered from zero without gaps. |
| `TimeSpanModule` | `Duration` values and map keys must match a .NET `TimeSpan`. | Writes `[-][d.]hh:mm:ss[.fffffff]`, truncated toward zero to 100 ns, so a negative value under 100 ns writes `00:00:00` with no minus. Does not enforce the .NET `TimeSpan` range: range-check before sending to .NET. Reads only that shape (two-digit hours 0 to 23, minutes and seconds 0 to 59, one to seven fraction digits) or ISO-8601; short forms such as `hh:mm`, a bare day count or culture-formatted text fail, so normalize them before reading. |
| `GeospatialModule` | Geospatial values travel as GeoJSON. | See Geospatial values. |
| `DerivedTypesModule(types)` | An interface- or base-typed value must round-trip. | See Polymorphic types. |
| `AcronymFriendlyCamelCaseNamingStrategy` | Property names must be camel case under the .NET acronym rule. | Not a module: `JsonMapper.builder().propertyNamingStrategy(AcronymFriendlyCamelCaseNamingStrategy())`. `IsCIA` becomes `isCIA`; `URLValue` stays `URLValue`. |

Registration order does not matter. A concept wrapping an enum or a `Duration` follows the enum and time-span modules registered on the same mapper.

## Polymorphic types

Mark every concrete implementation with `@DerivedType` (`io.cratis.fundamentals.serialization`), list the classes in one `DerivedTypes` registry and give the registry to the module. Nothing is scanned.

```kotlin
import com.fasterxml.jackson.annotation.JsonCreator
import com.fasterxml.jackson.annotation.JsonProperty
import io.cratis.fundamentals.jackson.DerivedTypesModule
import io.cratis.fundamentals.serialization.DerivedType
import io.cratis.fundamentals.serialization.DerivedTypes
import tools.jackson.databind.json.JsonMapper

interface Shape

@DerivedType("circle")
data class Circle @JsonCreator constructor(@param:JsonProperty("radius") val radius: Double) : Shape

val types = DerivedTypes.of(Circle::class.java)
val mapper = JsonMapper.builder().addModule(DerivedTypesModule(types)).build()
val json = mapper.writeValueAsString(Circle(2.0))        // {"radius":2.0,"_derivedTypeId":"circle"}
val shape = mapper.readValue(json, Shape::class.java)
```

- The identifier is a stable string, unique across the whole registry, written last as `_derivedTypeId` and read from any position. It is unrelated to Chronicle event types.
- The target is inferred from the interfaces the class implements, directly or through a superclass or another interface, ignoring JDK and Kotlin ones (`java.`, `javax.`, `kotlin.`): exactly one is the target; with none, the nearest superclass of your own is. A class with several must name it: `@DerivedType("circle", targetType = Shape::class)`. A named target may be any type the class is assignable to.
- Every superclass of your own is a target too, so a member declared as the base class resolves the same way.
- Annotate only concrete classes: not an interface, an abstract class, an enum or a concept.
- One module per mapper: a second `DerivedTypesModule` replaces the first, so put every family in the same registry. `DerivedTypes.EMPTY` registers nothing.
- Reading checks the declared type. When it has a derived class in the registry and no Jackson type information (`@JsonTypeInfo` or default typing) applies, a missing `_derivedTypeId` reads as `null` and an unknown, `null` or non-text identifier fails. Any other declared type gets plain Jackson handling, so reading it as an interface or abstract class fails unless your own Jackson setup handles it.
- Writing checks the runtime class. A registered class written by runtime value adds `_derivedTypeId` to its object, whatever the declared type, `Object` included; one whose body is not a JSON object fails to write. A writer fixed to an interface type is not covered. An annotated class that is not in the registry fails to write when it is assignable to a type that has a derived class in the registry. Any other class is written by plain Jackson, without `_derivedTypeId`.
- Property naming, creators and custom serializers of the body stay Jackson's. Serialize by runtime value (`writeValueAsString(value)`).
- Query the registry with `derivedTypeFor(target, DerivedTypeId(id))`, `targetTypeFor(type)`, `isDerivedType(type)`, `hasDerivatives(type)` and `typesWithDerivatives`.

## Geospatial values

`Point(longitude, latitude)`, `LineString`, `LinearRing` and `Polygon(shell, holes)` are in `io.cratis.fundamentals.geospatial`. Longitude comes first. The constructors validate nothing; `GeospatialModule` validates on read.

```kotlin
val mapper = JsonMapper.builder().addModule(GeospatialModule()).build()
mapper.writeValueAsString(Point(10.5, 59.25))   // {"type":"Point","coordinates":[10.5,59.25]}
```

- `Point`, `LineString` and `Polygon` are written as `{"type":…,"coordinates":…}`. A `LinearRing` travels only inside a `Polygon`.
- A read fails when `type` does not match, a coordinate is not exactly two numbers, a line has fewer than two points, a polygon has no ring, or a ring has fewer than four points or is not closed.

## Failures

| Symptom | Cause |
| --- | --- |
| Databind error `Could not create <concept>: …` | The JSON value is the wrong kind, the concept's validation rejected it, or the concept has none of the three construction shapes. The cause carries the detail. |
| `IllegalArgumentException` from `DerivedTypes.of` | A class without `@DerivedType`, a blank or duplicate identifier, an annotated interface, abstract class, enum or concept, several interfaces without `targetType`, or a `targetType` the class does not implement. |
| Databind error `Unknown derived type identifier` | The payload names an identifier that is not in the registry. |
| An interface-typed property reads as `null` | The payload has no `_derivedTypeId`. |
| Concepts change shape in an Arc host | A Fundamentals module was added to Arc's mapper. Remove it. |
