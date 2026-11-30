<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/csharp.md -->
# Declare an author name and author ID

Give the scalar and the identity different types. An author name describes the author; an author ID addresses that author's history.

1. Name the type after the business value, not its representation.
2. Declare an ordinary scalar as a record over `ConceptAs<T>`, including entity IDs that do not address event history. Use a structured record for a group of related fields, not a scalar concept with extra mutable properties.
3. Use `EventSourceId<T>` only for an identity that addresses Chronicle history. Give a GUID-based identity a `New()` factory when this application owns its creation.
4. Use `AuthorId` for `RegisterAuthor.Id` and `Author.Id`. **Choose a primitive wire boundary when** the existing contract requires it: keep `Name` a `string` on `RegisterAuthor`, `AuthorRegistered` and `Author`, and use `AuthorName` in process; the direct append service (`cratis-chronicle-record-event` skill in `cratis/chronicle/client-dotnet`) unwraps `name.Value`. Check the destination with `ShouldHaveAppendedEvent<RegisterAuthor, AuthorRegistered>(id, e => e.Name == "Aster")` in a backend spec (`cratis-specifications-exercise-backend` skill in `cratis/application`).

## Declare the Library types

In the Library backend, reference `Cratis.Fundamentals` for `ConceptAs<T>` and `Cratis.Chronicle` for `EventSourceId<T>`. Keep the declarations in separate files beside their owning feature:

```csharp
using Cratis.Concepts;

namespace Library.Features.Authors;

public record AuthorName(string Value) : ConceptAs<string>(Value);
```

```csharp
using System;
using Cratis.Chronicle.Events;

namespace Library.Features.Authors;

public record AuthorId(Guid Value) : EventSourceId<Guid>(Value)
{
    public static AuthorId New() => new(Guid.NewGuid());
}
```

## When it goes off the usual path

- **Two entities both use GUIDs:** give each its own concept. At the call site, accept `AuthorId` rather than `Guid` so passing a book's ID is a compile-time error. Convert wire text at the boundary, not in each handler.

## Avoid

- Don't use an unlabelled `Guid` for the command key; use `AuthorId`.
- Keep the stable `AuthorId` separate from `Name`. A business constraint may make names unique without making them the history address.
- For an invariant of `AuthorName`, use concept validation (`cratis-arc-validate-command` skill in `cratis/arc/csharp`). For this command's plain `string Name`, put the empty-name rule in `RegisterAuthorValidator` instead.

## Related skills

- Discover the timeline (`cratis-modeling-discover-timeline` skill in `cratis/screenplay`) to identify the thing that owns the history.
- Declare the command (`cratis-arc-declare-command` skill in `cratis/arc/csharp`) once the request values are named.

## Choose who creates the value

Use `IGeneratable<T>` for context-free creation; use `IGeneratableInContext<T>` when the value depends on captured time or tenant. Do not read a new wall clock in the latter. Context-based UUIDv7 requires a context time. A sortable ID gives neither authorization nor a uniqueness constraint. Keep client-owned, natural and issuer-owned keys rather than replacing them with random ones. Test the factory directly and pin its named value separately in a pipeline scenario to prove wiring.

- `Guid.Empty` and numeric `0` still select real histories. For example, `EventSourceId<Guid> typed = Guid.Empty; EventSourceId history = typed;` does not produce `EventSourceId.Unspecified`. An actual empty string converts to `Unspecified`; reject it when a history is required. Use nullable values for absence and reserve a non-null concept sentinel only when the domain defines one. Spec zero-GUID, zero-number and empty-string inputs separately.
- Use `GenerateValue.Pattern(pattern)` for a patterned ID or supply a checksum when the contract calls for one. For date segments use `IGeneratableInContext<T>` and `GenerateValue.Pattern(pattern, context)`; dates come from UTC `context.Now`, never a new clock read. If checksummed, verify with `GenerateValue.HasValidChecksum(value, checksum)`. Check the UTC date at an offset crossing midnight. Assert `MissingGenerationTime` when the captured time is absent.

For GeoJSON reuse `Point`, `LineString` and `Polygon`; coordinates are longitude then latitude. Changing a persisted shape requires migration, not just renaming a CLR type.
