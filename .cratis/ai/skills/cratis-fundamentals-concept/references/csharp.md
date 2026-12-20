<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/csharp.md -->
# Concepts in C#

## Contents

- Declare
- Event-source identity
- How it travels
- Validation
- Protected values
- Gaps and analyzers
- Common mistakes

## Declare

A concept is a positional `record` deriving from `ConceptAs<T>` (`Cratis.Concepts`), where `T` implements `IComparable`. The base supplies `Value`, the implicit conversion to `T`, ordering and a `ToString()` of the value, and rejects a null value with `ArgumentNullException`.

```csharp
using Cratis.Concepts;

public record CustomerName(string Value) : ConceptAs<string>(Value)
{
    public static implicit operator CustomerName(string value) => new(value);
}

public record PageCount(int Value) : ConceptAs<int>(Value);
```

- Declare it as a `record` with exactly one wrapped value; a second property is lost on every surface because only `Value` is serialized.
- Keep the constructor a plain wrapper. JSON, route and query binding, MongoDB and the EF Core converters from `BaseDbContext`, `ApplyConceptAsConversion` or `.AsConcept()` convert the incoming value to the backing type, call the constructor with it, and then set `Value` back to that converted value if the constructor changed it. The EF Core converter that `AddConceptAsSupport()` installs keeps what the constructor produced instead. A trim or case change in the constructor or base argument therefore applies on some paths and not others; a constructor that throws still rejects the value. To handle non-canonical input, reject it in a `ConceptValidator<>`, which Arc applies when it validates commands, queries and MVC models (reading JSON or storage does not validate), or normalize it in a named factory method that your boundary code calls.
- Add the `T` to concept implicit operator only when callers benefit; it is not required by any Cratis surface.
- Model absence as a nullable reference (`CustomerName?`). `ConceptAs<Guid?>` violates the `IComparable` constraint.
- Add a `NotSet` or `Empty` value only when the domain reserves that backing value.
- `ToString()` is sealed on the base, so a concept cannot override it. Format for display in the caller.
- Concepts order by their wrapped value: `<`, `>`, `CompareTo` and `OrderBy` work directly, and a null concept sorts before every value. `<=` and `>=` throw `NullReferenceException` when the left operand is null, so guard or compare `.Value` when a concept may be null. The non-generic `CompareTo(object)` takes a concept with the same wrapped type; a raw value such as a `string` throws `InvalidCastException`.
- Edge case, a nullable primitive assigned to an optional concept: the operator above throws `ArgumentNullException` for a null input. Declare it nullable-returning instead (it replaces the plain operator; a type cannot declare both) so null yields a null concept. Keep `[return: NotNullIfNotNull]`; without it every assignment of a non-null primitive to a non-nullable concept gets a nullable warning:

  ```csharp
  [return: NotNullIfNotNull(nameof(value))] // System.Diagnostics.CodeAnalysis
  public static implicit operator CustomerName?(string? value) => value is null ? null : new(value);
  ```

## Event-source identity

An identity that addresses an event history derives from `EventSourceId<T>` (`Cratis.Chronicle.Events`), itself a `ConceptAs<T>`. It converts implicitly to `EventSourceId`, so `Append` and specs take it directly.

```csharp
using Cratis.Chronicle.Events;

public record CustomerId(Guid Value) : EventSourceId<Guid>(Value)
{
    public static CustomerId New() => new(Guid.NewGuid());
}
```

`Guid` and `string` are the default backing types. `EventSourceId<T>` also accepts a number, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, or a concept wrapping one of these; the stream id is its text in the invariant culture, and `EventSourceId<T>.From(eventSourceId)` parses it back. `EventSourceId.Unspecified` is the empty string of the untyped id only: `Guid.Empty` or `0` in a typed identity is a real, specified stream id, so never use one as "no value".

An identity of a record that lives only in MongoDB or a relational store stays a plain `ConceptAs<Guid>`. Generation strategies are in `cratis-fundamentals-name-value` (where installed).

Arc resolves a command's event source from the first public property that is an `EventSourceId`, derives from `EventSourceId<T>`, or is marked `[Key]` (`Cratis.Chronicle.Keys`); its text form becomes the id. A concept that merely converts implicitly to `EventSourceId` is not recognized. When several properties qualify, implement `ICanProvideEventSourceId` on the command to choose explicitly.

## How it travels

Every surface below is automatic in an Arc host; no attribute or registration per concept is needed.

| Surface | Behavior |
| --- | --- |
| JSON (`System.Text.Json`) | Arc and Chronicle use the Fundamentals converters: a concept is written as its value and a collection of concepts as an array of values. |
| Route and query string values | Arc registers a type converter for every concept at startup, so a concept parameter binds from the raw text. |
| MongoDB | Arc registers a serialization provider: the value is stored as the BSON primitive (Guid as standard binary UUID), `null` as BSON null; a legacy `{ Value: ... }` document still reads. |
| EF Core | `BaseDbContext` applies value converters and comparers to every concept property. A plain `DbContext` calls `modelBuilder.ApplyConceptAsConversion(modelBuilder.Model.GetEntityTypes(), Database.GetDatabaseType())` in `OnModelCreating`, or `.AsConcept(databaseType)` on one property builder; use the Arc context registration helpers, or `AddConceptAsSupport()` on the options builder, to also translate concepts in LINQ. A Guid concept maps to a string on SQLite. |
| Chronicle events and read models | Event content and read models are serialized with the same converters; the generated JSON schema describes the wrapped type, so a concept and its primitive are the same schema. |
| Projection keys | `UsingKey(e => e.CustomerId)` and composite-key parts accept a concept; the key is its value. |
| Command identity | See Event-source identity above. |
| Proxies and OpenAPI | The proxy generator unwraps `ConceptAs<T>` to the TypeScript type of `T`: a Guid concept becomes `Guid` from `@cratis/fundamentals` and travels as its string form. The concept name does not appear in the client. |

With Arc's Chronicle integration, a command whose non-nullable concept property arrives as `null` is rejected with a validation failure before the handler runs. Only the command's own public settable properties are checked; the resolved event-source key (it becomes an unspecified id instead) and concepts nested inside other records are not. Declare `CustomerName?` to make a concept optional.

## Validation

Shared rules for a concept live in one `ConceptValidator<T>` (`Cratis.Arc.Validation`); Arc discovers it and runs it wherever the concept appears in a command or query.

```csharp
using Cratis.Arc.Validation;

public class CustomerNameValidator : ConceptValidator<CustomerName>
{
    public CustomerNameValidator()
    {
        RuleFor(_ => _).NotEmpty().MaximumLength(100);
    }
}
```

A rule that applies only to commands or only to queries takes `.WhenCommand()` or `.WhenQuery()` at the end of its chain; group several such rules in `WhenCommand(() => { ... })` or `WhenQuery(() => { ... })` inside the validator's constructor.

In an owner's validator, `RuleFor(c => c.Name).IgnoreConceptRules()` skips the concept validator for that one member in Arc's command pipeline; chain the owner's own rules after it. It is not an opt-out from MVC validation.

## Protected values

Mark the concept type, not each property, so every command and event that carries it inherits the marking:

- Personal data: `[PII]` (`Cratis.Chronicle.Compliance.GDPR`). It encrypts, enrolls the value in erasure and keeps it off the causation chain. A read model that holds the value needs the marking too; a PII concept property carries it.
- An operational secret (API key, token, password): `[Encrypted]` (`Cratis.Chronicle.ProtectedValues`) plus `[NotAudited]` (`Cratis.Arc.Chronicle.Commands`); `[Encrypted]` alone still writes the command input to the causation chain. `[Encrypted(EncryptionScope.Namespace)]` or `EncryptionScope.Global` shares one key instead of one per subject. `[NotAudited]` on the concept type keeps its values off the chain wherever a command carries it.
- Never put `[PII]` or `[Encrypted]` on an `EventSourceId<T>` concept, and never combine `[PII]` with `[Encrypted]`.

## Gaps and analyzers

| Diagnostic | Meaning |
| --- | --- |
| ARC0009 | The concept is a `class`; declare it as a `record`. |
| ARC0013 | A validator rule dereferences a possibly-null concept; validate the concept itself first. |
| ARC0015 | A query parameter is declared as a primitive and converted inside the method, so the concept's validator never runs; declare the parameter as the concept. |
| ARCCHR0002 | Several command properties can supply the event source; make the non-subject ones plain `ConceptAs<T>` or implement `ICanProvideEventSourceId`. |
| CHR0026 / CHR0034 / CHR0052 / CHR0053 | Redundant `[Key]` on an `EventSourceId<T>`, `[PII]` or `[Encrypted]` on one, or `[PII]` with `[Encrypted]`. |

## Common mistakes

- Passing a primitive to a query and wrapping it later bypasses concept validation.
- Registering JSON converters does not register text binding.
- Without a concept converter, `JsonSerializerOptions` serializes a concept as an object instead of its wrapped value. Custom options can register the converter explicitly.

For a host that uses neither Arc nor Chronicle (registering the JSON and type converters yourself), the Cratis JSON defaults, polymorphic members (`[DerivedType]`), dictionaries keyed by an object, geospatial values and the reflection helpers for concepts, read [JSON and typed values](csharp-serialization.md).
