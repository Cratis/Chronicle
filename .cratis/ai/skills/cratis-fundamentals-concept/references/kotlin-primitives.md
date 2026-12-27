<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/kotlin-primitives.md -->
# Other Fundamentals types in Kotlin

## Contents

- Correlation id
- Result and Catch
- Name casing
- Storage naming policies
- Geospatial values
- Not in this SDK

Everything here is in the `io.cratis:fundamentals` artifact, which Arc and Chronicle already expose. None of it needs JSON or Spring. Names in the examples are illustrative.

## Correlation id

`CorrelationId` is a concept wrapping a `UUID` (`io.cratis.fundamentals.execution`). `CorrelationId.create()` makes a random one; `CorrelationId.NOT_SET` is the all-zero value.

`CorrelationIdContext` holds the current id **per thread**. Bind it when work starts and clear it when work ends:

```kotlin
import io.cratis.fundamentals.execution.CorrelationId
import io.cratis.fundamentals.execution.CorrelationIdContext

val correlation = CorrelationIdContext.shared()
correlation.set(CorrelationId(incomingId))      // incomingId: UUID
try {
    handle(correlation.current)
} finally {
    correlation.clear()
}
```

| Member | Behavior |
| --- | --- |
| `CorrelationIdContext.shared()` | The process-wide context. **Default.** Chronicle's `correlationIdManager` reads and writes this one, so an append without an explicit correlation id carries the id you bind. |
| `CorrelationIdContext()` | A context isolated from the shared one and from every other instance. For specs. |
| `current` | The id bound to this thread. With nothing bound, it generates a new id and keeps it for the thread. It never returns `NOT_SET` unless you bound that value. |
| `set(id)` | Binds the id for this thread. |
| `clear()` | Removes the binding. Always call it in `finally` on a pooled thread. |

- Nothing is inherited or propagated: a new thread, an executor task, or a coroutine resuming on another thread sees no binding. Read the id before the hop and bind it again after.
- There is no scope stack; `set` overwrites, and nothing restores the previous id.
- Never save `current` so you can restore it later. On a thread with no binding, that read generates and binds a fresh id, and restoring it leaves a stale id on a pooled thread. End every unit of work with `clear()`.
- Depend on `CorrelationIdAccessor` (read) or `CorrelationIdModifier` (`set`, `clear`) where a component needs only one side; `CorrelationIdContext` implements both.
- In an Arc host a command or query carries its own correlation id on its context, and Arc's Chronicle integration passes that id to the events it appends. Bind this context only for work you start yourself, such as a worker or a scheduled job.

## Result and Catch

Sealed outcome types in `io.cratis.fundamentals.monads`. Arc brings in an `io.cratis:fundamentals` that contains them; a project that uses only Chronicle still gets one that predates them, so declare a direct `io.cratis:fundamentals` dependency on a release that contains them. Return one where failure is an expected outcome the caller must handle; throw for everything else.

| Type | Success carries | Failure carries | Factories |
| --- | --- | --- | --- |
| `Result` | nothing | nothing | `success()`, `failed()` |
| `ResultWithError<TError>` | nothing | an error value | `success()`, `failed(error)` |
| `ResultWithValue<TResult, TError>` | a value | an error value. **Default** | `success(value)`, `failed(error)` |
| `Catch` | nothing | a caught `Exception` | `success()`, `failed(exception)` |
| `CatchWithValue<TResult>` | a value | a caught `Exception` | `success(value)`, `failed(exception)` |
| `CatchWithError<TResult, TError>` | a value | an error value **or** a caught `Exception` | `success(value)`, `failed(error)`, `failed(exception)` |

```kotlin
import io.cratis.fundamentals.monads.ResultWithValue

fun parseQuantity(text: String): ResultWithValue<Int, String> {
    val quantity = text.toIntOrNull() ?: return ResultWithValue.failed("Not a number: $text")
    return ResultWithValue.success(quantity)
}

val message = when (val result = parseQuantity("12")) {
    is ResultWithValue.Success -> "Quantity ${result.value}"
    is ResultWithValue.Failure -> result.error
}
```

- Every type has `isSuccess`. All but the plain `Result` also have `match(…)` to produce a value, `switchOn(…)` for side effects, and `tryGetResult()`, `tryGetError()` or `tryGetException()` returning `Optional`, as far as the type carries that part. `CatchWithError` takes three branches: value, error, exception.
- The `Catch` types have `rethrowError()`: it throws the captured exception itself, and does nothing on success or on an error value.
- `isSuccess` is a property. Every case is a sealed subclass, so `when` is exhaustive.
- Importing `io.cratis.fundamentals.monads.Result` shadows `kotlin.Result`; import it with an alias when a file needs both.
- A payload is never `null`; passing `null` throws `NullPointerException`. For an optional value use a nullable type (`T?`); there is no option type.
- The `Catch` types hold an `Exception`, never a JVM `Error`.
- When the error type of a `CatchWithError` is itself an exception class, build the case directly with `CatchWithError.Failure(error)`, because `failed(exception)` records it as caught.
- Nothing converts between the types implicitly.

## Name casing

```kotlin
import io.cratis.fundamentals.strings.toCamelCase
import io.cratis.fundamentals.strings.toPascalCase

"OrderNumber".toCamelCase()   // orderNumber
"IsCIA".toCamelCase()         // isCIA
"URLValue".toCamelCase()      // URLValue
"order".toPascalCase()        // Order
```

- `toCamelCase` lowers the first letter. A name starting with two capitals, or with anything but a capital, is returned unchanged.
- `toPascalCase` raises only the first letter.
- Casing is culture-invariant and matches the .NET rule, so names agree across SDKs.

## Storage naming policies

`NamingPolicy` (`io.cratis.fundamentals.serialization`) turns a class into a storage name and a member into a stored member name.

| Policy | Read-model name | Member name |
| --- | --- | --- |
| `DefaultNamingPolicy()` | English plural of the simple class name: `Person` gives `People`. **Default** | Unchanged |
| `DefaultNamingPolicy(false)` | The simple class name | Unchanged |
| `CamelCaseNamingPolicy()` | Plural, then camel case: `people` | Camel case |
| `CamelCaseNamingPolicy(false)` | Camel case of the simple class name | Camel case |
| Your own `NamingPolicy` | `getReadModelName(type)` | `getPropertyName(name)`, unchanged unless you override it |

```kotlin
import io.cratis.fundamentals.serialization.CamelCaseNamingPolicy
import io.cratis.fundamentals.serialization.DefaultNamingPolicy
import io.cratis.fundamentals.serialization.NamingPolicy

class Person

DefaultNamingPolicy().getReadModelName(Person::class.java)        // People
DefaultNamingPolicy(false).getReadModelName(Person::class.java)   // Person
CamelCaseNamingPolicy().getReadModelName(Person::class.java)      // people

class PrefixedNames : NamingPolicy {
    override fun getReadModelName(readModelType: Class<*>): String = "app_${readModelType.simpleName}"
}
```

- A policy must return the same non-blank name for the same class every time and must not read request state.
- The name must equal the collection the read model is really stored in. A mismatch reads an empty collection without an error.
- A class's own name annotation is not consulted by these policies.
- Where a policy is plugged in belongs to the integration: Arc's Spring Data MongoDB support in `cratis-arc-spring-data-kotlin` (where installed). Chronicle names read-model containers with its own policy type.

## Geospatial values

```kotlin
import io.cratis.fundamentals.geospatial.LinearRing
import io.cratis.fundamentals.geospatial.Point
import io.cratis.fundamentals.geospatial.Polygon

val depot = Point(10.5, 59.25)          // longitude, latitude
val zone = Polygon(LinearRing(Point(0.0, 0.0), Point(4.0, 0.0), Point(4.0, 3.0), Point(0.0, 0.0)))
```

| Type | Holds |
| --- | --- |
| `Point(longitude, latitude)` | One position, longitude first. |
| `LineString(points)` | Two or more points; list or varargs. |
| `LinearRing(points)` | A closed ring: at least four points, the last equal to the first; list or varargs. |
| `Polygon(shell, holes)` | An outer ring and optional inner rings; `holes` defaults to empty. |

They are plain value types with value equality. The constructors validate nothing, so check the rules above yourself. For GeoJSON on a mapper you own, see [Standalone JSON](kotlin-json.md). Geospatial properties on Chronicle events and read models belong to `cratis-chronicle-record-event` (where installed).

## Not in this SDK

| .NET Fundamentals capability | Do this instead |
| --- | --- |
| Type discovery and convention binding | `cratis-fundamentals-type-discovery` (where installed). |
| Typed metrics and spans | `cratis-fundamentals-telemetry` (where installed). |
| Correlation id that flows across async calls | Bind per thread, as above. |
| Option type | A nullable type (`T?`). |
| Implicit conversion between a concept and its value | Construct and call `value()`. |
| A registry of every concept on the classpath | Pass the classes you need to `ConceptDescriptor.of`. |
