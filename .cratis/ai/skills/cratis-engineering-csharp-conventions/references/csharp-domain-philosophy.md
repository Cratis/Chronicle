<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp-domain-philosophy.md -->
# Domain philosophy

## Contents

- CUPID characteristics
- Cohesion over layers
- Ubiquitous language
- Pluralization
- Twelve-factor operability
- Frictionless dependencies
- Immutability and side effects

## CUPID characteristics

Cratis favors the CUPID characteristics over a strict SOLID reading:

| Letter | Characteristic | What it means |
| --- | --- | --- |
| **C** | Composable | Parts play nicely together with minimal coupling and can be assembled freely |
| **U** | Unix philosophy | Do one thing well — focused, single-purpose components |
| **P** | Predictable | Deterministic behavior, consistent output, no surprises |
| **I** | Idiomatic | Code feels natural for the language and its ecosystem |
| **D** | Domain-based | Domain vocabulary and structure, not technical vocabulary |

## Cohesion over layers

Do not split code by technical role.

```
# Avoid — layered by technical role
Models/
  <Model>.cs
Controllers/
  <Name>Controller.cs
Services/
  <Name>Service.cs
Events/
  <Name>Event.cs
```

Group by feature instead, so everything that changes together lives together.
Feature folders sit directly under the source root; there is no `Features/`
wrapper.

```
# Preferred — cohesive by feature
<Feature>/
  <Behavior>/
    <Behavior>.cs          ← the backend artifacts for this behavior
    <Behavior>.ts          ← generated from <Behavior>.cs; never edit
    <Behavior>Dialog.tsx   ← its screen, named for its role
  <OtherBehavior>/
    <OtherBehavior>.cs
    <OtherBehavior>.ts
    <OtherBehavior>Page.tsx
```

Name the screen for what it renders: `<Behavior>Dialog.tsx` for a dialog that
submits a command, `<Behavior>Page.tsx` for a page that shows a query. Never
name it `<Behavior>.tsx`. In the application template's setup, proxy generation
names each generated `.ts` file after the `.cs` file that holds the owning
type, when the build's portable debug information resolves that file; an
artifact it cannot resolve gets a file named after the artifact instead. The
namespace, not the location of the `.cs` file, decides the folder. Artifacts
therefore share one `.ts` file only when both the resolved file name and the
namespace-derived folder match: a `.cs` file that declares types in two
namespaces produces two modules, and the `.ts` sits beside its `.cs` only while
the namespace matches the folder path. Keep a type in one `.cs` file; for a
type split across files the name comes from whichever file resolves first. With
both in place `<Behavior>.ts` already belongs to the generated client, and a
`.ts` and a `.tsx` file must not share a base name in one folder. `cratis-platform-deliver-slice`
(`references/csharp.md`, Layout) owns the full slice layout.

Frontend and backend concerns naturally separate into different projects, but
each project keeps the cohesive feature structure inside it.

## Ubiquitous language

Name after the domain concept, not the technical pattern.

| Domain-named | Tech-named |
| --- | --- |
| `Orders` | `OrderController`, `OrderManager` |
| `PlaceOrder` | `PlaceOrderHandler`, `PlaceOrderCommand` |
| `OrderPlaced` | `OrderPlacedEvent` |
| `OrderNotFound` | `OrderNotFoundException`, `NotFoundException` |
| `OrderId` | a raw `Guid orderId` |

## Pluralization

Features are groupings, so pluralize them consistently across folder, route, and
schema: `Orders/`, `/api/Orders/{orderId}`, an `Orders` schema.

## Twelve-factor operability

Systems follow the twelve-factor guidance for scalability, maintainability, and
operability:

- Configuration comes from the environment, never hardcoded.
- Processes are stateless.
- Logs are treated as event streams.
- Setup is declarative so an environment can be replicated.

## Frictionless dependencies

Healthy dependencies mean fast, independent releases. If two components must
have their releases coordinated, that is unhealthy coupling — address it through
events, an interface, or package versioning rather than accepting the lockstep.

## Immutability and side effects

Favor immutable designs to reduce side effects:

- Records with `init`-only properties.
- Return a new instance rather than mutating an existing one.
- Expose immutable collections or immutable snapshots of owned state. Returning
  a mutable list or dictionary through a read-only interface still lets a caller
  cast it back and modify it.
- The owner of state is responsible for its mutations. Keep the elements immutable
  too if callers must not change them.
