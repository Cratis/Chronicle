<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp-structure.md -->
# Lay out a slice in C#

## Contents

- Setup
- Layout
- Event source
- Deciding
- Serving



Names are illustrative (a parking office issuing permits); use the application's own domain language.

## Setup

- Start from the `cratis` template (`cratis new --language csharp -n <Name>`; `--database` picks
  `mongodb`, `postgresql`, `mssql` or `sqlite`) or follow
  `cratis-platform-start-application`. The host calls `AddCratis` on the builder and `UseCratis` on the app.
- The `Cratis` package adds global usings for Arc commands, queries, validation and authorization, Chronicle
  events, projections, reducers, reactors and read models, `Cratis.Concepts` and FluentValidation. Add
  `using Cratis.Chronicle.Keys;` for `[Key]`, `using Cratis.Arc.Chronicle.Reactors;` for `Invoke`,
  `Refused` and `[ExecuteCommandsAsSystem]`, and `using Cratis.Monads;` for `Result<,>`.
- Specifications have two placements. Use the one the application already has; never add a second.
  - Default, for an application created from the template: a separate `<App>.Specs` project that
    references the application, `Cratis.Arc.Chronicle.Testing` and `Cratis.Specifications.XUnit.v3`. Its
    folders mirror the slice path. The template has no such project; add it.
  - An application that already keeps specifications beside its slices (a Stage-rendered application
    does): add the spec folder beside the slice and keep the project's Debug-only setup. See
    `cratis-specifications-exercise-backend`, `references/csharp-colocated.md`.

## Layout

The slice folder sits under the application project and holds backend, generated client and screen
together. The namespace is the project's `RootNamespace` followed by the folder path; the project's
folder name plays no part. A shared identity lives at feature level.

```text
Permits/Issuing/PermitId.cs            shared identity of the feature
Permits/Issuing/Issue/Issue.cs         command, validator, event type
Permits/Issuing/Issue/Issue.ts         generated from Issue.cs - never edit
Permits/Issuing/Issue/IssueDialog.tsx  screen part of the slice
Permits/Issuing/Issue/index.ts         exports the proxies (generated lines) and the screen (your line)
Permits/Issuing/Active/Active.cs       read model, projection, query
Permits/Issuing/Active/Active.ts       generated
Permits/Issuing/Active/ActivePage.tsx
Permits/Issuing/Issuing.tsx            composition page mounting both screens
Permits/Issuing/index.ts               exports the composition page
App.tsx                                one route per feature, to its composition page
```

- Name a screen for its role (`IssueDialog.tsx`, `ActivePage.tsx`), never `<Slice>.tsx`: `<Slice>.ts` is
  the generated proxy, so `./Issue` would be ambiguous.
- The application shell lives in root-level `Layout/` and components used by several features in
  `Components/<Group>/`. Neither holds a slice's behaviour.
- Where every frontend file goes, and how a screen is exported, mounted and routed:
  `cratis-arc-react-bind-slice`, `references/typescript-structure.md`.
- The template's sample Registration slice contains a reactor that only logs, as a demonstration. Do not
  copy it into a new slice: a state change needs no reactor.

The template configures this: proxies are written into the project directory, the root namespace is
skipped, one `.ts` is generated per `.cs` file, and existing files are not deleted. A folder's `index.ts`
is a merge target: the generator adds exports for generated files and keeps yours.

## Event source

```csharp
using System;
using Cratis.Chronicle.Events;

public record PermitId(Guid Value) : EventSourceId<Guid>(Value)
{
    public static PermitId New() => new(Guid.NewGuid());
}
```

- Arc picks the command's event source before the handler runs, in this order: an
  `ICanProvideEventSourceId` implementation; else the first public property typed `EventSourceId`, derived
  from `EventSourceId<T>`, or marked `[Key]`; else a newly generated identity.
- Declare exactly one candidate: a typed property and a `[Key]` property have equal priority. An ordinary
  `ConceptAs<Guid>` is not a candidate; derive the identity from `EventSourceId<Guid>`.
- A command that changes an existing entity carries its identity as input
  (`record RevokePermit(PermitId Permit)`). A creating command may return a new `PermitId` with its events:
  the returned identity becomes the append target, but cannot change what the decision already read.
- Return `EventForEventSourceId(otherId, @event)` only for an event that belongs to another entity.

## Deciding

```csharp
[Command]
public record IssuePermit(string Plate)
{
    public (PermitId, PermitIssued) Handle()
    {
        var permit = PermitId.New();
        return (permit, new(Plate));
    }
}

public class IssuePermitValidator : CommandValidator<IssuePermit>
{
    public IssuePermitValidator() =>
        RuleFor(c => c.Plate).NotEmpty().WithMessage("Plate is required");
}

[EventType]
public record PermitIssued(string Plate);
```

| Capability | C# form |
| --- | --- |
| Command | `[Command]` record with a public `Handle()` (`cratis-arc-declare-command`) |
| Returned events | Return one event, a collection, or a tuple with a response value; never append inside `Handle()` |
| Response value | A tuple element; a returned `EventSourceId<T>` also retargets the append |
| Server-generated value | A `[GeneratedValue("permitId")]` `Handle` parameter whose concept implements `IGeneratable<TSelf>` (static `New()`); it is not part of the request or the proxy. As an append target it must be a new event source, refused as `GeneratedIdentifierCollision` otherwise; `Freshness = GeneratedValueFreshness.Unguarded` opts out (`cratis-arc-declare-command`) |
| Secret field | `[NotAudited]` on the property (positional record: `[property: NotAudited]`) or the whole command keeps its value out of the causation recorded with every appended event; personal data takes Chronicle's `[PII]` instead (`cratis-fundamentals-name-value` where installed) |
| Refusal from the decision | Return `Result<TEvent, ValidationResult>` with `ValidationResult.Error("...")`; an empty return is not a refusal |
| Event type | `[EventType]`; its id is the record's name unless given, so renaming a stored event changes its identity (`cratis-chronicle-evolve-event` where installed) |
| Input validation | Dependency-free `CommandValidator<T>` with built-in FluentValidation rules, or validation attributes (`cratis-arc-validate-command`) |
| Rule over stored state | Take the read model as a `Handle` parameter and return the refusal; acquire or combine data in `Provide` first when needed. Read protection is on by default (`cratis-chronicle-protect-decision`) |
| Uniqueness | `[property: Unique("Name")]` on the event, or an `IConstraint` (`cratis-chronicle-constrain-append`) |
| Authorization | `[Roles("...")]` or `[Authorize(Policy = "...")]` on the command (`cratis-arc-authorize-request` where installed) |
| Command operation | Return an `ICommandOperation` with `Execute` and `Compensate` from `Handle` (`cratis-arc-declare-operation` where installed) |

## Serving

```csharp
[ReadModel]
[FromEvent<PermitIssued>]
public record ActivePermit(Guid Id, string Plate)
{
    public static ISubject<IEnumerable<ActivePermit>> AllActivePermits(IMongoCollection<ActivePermit> collection) =>
        collection.Observe();
}
```

- `[FromEvent<T>]` maps same-named event properties; the `Id` property receives the event source id.
  Use `IProjectionFor<T>` for joins, children or removals the attributes cannot express
  (`cratis-chronicle-project-view`), and `IReducerFor<T>` for a fold (`cratis-chronicle-reduce-state` where installed).
- A static method on the read model is a query. Returning `ISubject<...>` from `.Observe()` makes it
  observable; returning the value makes it a snapshot. With Entity Framework Core inject the
  `DbContext` and call `.Observe()` on its set (`cratis-arc-expose-query`).
- Return `IQueryable<T>` for a collection that can grow: Arc applies the caller's page and sort
  (`cratis-arc-page-query` where installed).
