---
name: cratis-fundamentals-concept
description: Use when declaring a single-primitive domain concept or fixing its binding, validation, routing or persistence; also for Fundamentals value types (polymorphic `_derivedTypeId`, object-keyed maps, date/time/duration, GeoJSON, option/result), JSON and naming policies. Not for generating IDs or placing shared concepts (`cratis-fundamentals-name-value` where installed), multi-field values or closed sets.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/SKILL.md -->

# Concepts

## Contents

- When to use one
- When not to
- Default path
- How Cratis handles a concept
- Capability catalog
- Other Fundamentals value types
- Changing a concept
- Done when

A concept is a value type that wraps exactly one primitive (string, number, boolean, UUID and, in some SDKs, date, time or duration) and gives it domain meaning: `CustomerId` instead of a UUID, `CustomerName` instead of a string. The compiler then rejects a customer's id where an order's was expected, and a rule that belongs to the value is written once. Names in this skill and its references are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed. For standalone .NET JSON and text binding, read `references/csharp-serialization.md`.

## When to use one

- **Every identity**: entity, aggregate and event-source identities.
- **Every value with a domain meaning or constraint**: names, codes, e-mail addresses, quantities, amounts.
- **Everywhere such a value appears**: command properties, event properties, read-model properties, query parameters and handler signatures. Convert to and from the primitive only at the edge of the system.

## When not to

- A flag, counter, paging argument or technical value with no meaning beyond its type.
- Several fields that belong together (an address): a record whose members are concepts.
- A closed set of values: an enum.
- Framework or infrastructure APIs that expect the primitive: unwrap at that call.
- Choosing how an identity value is generated: `cratis-fundamentals-name-value` (where installed).

## Default path

1. Declare the concept beside the feature that owns its meaning, wrapping exactly one primitive. Share it only when a second feature uses the same meaning, not just the same shape.
2. If the value addresses an event history, declare it in the SDK's event-source identity form; every other identity is a plain concept.
3. Type every command property, event property, read-model property and query parameter as the concept itself. A primitive converted inside the handler skips the concept's validator.
4. Put the rules that belong to the value in one concept validator, if your SDK has concept validators; otherwise in a constructor or parse function the concept owns.
5. If the value is personal data, mark the concept type where your SDK supports concept-level marking, so every event that carries it is covered; otherwise mark each field. Never mark the event-source identity.
6. Register storage conversion only where your SDK does not convert concepts automatically.
7. Send one value through each surface it crosses (HTTP, event store, database) and check that the encoded form is the bare primitive.

## How Cratis handles a concept

A correctly declared and registered concept is its bare primitive everywhere outside the code: `"3f2a..."`, never `{"value": "3f2a..."}`.

| Surface | Behavior |
| --- | --- |
| JSON over HTTP | Commands, queries and results carry the primitive; binding rebuilds the concept. |
| Route and query values | Bound from the raw text into the concept. |
| Chronicle events and read models | Stored as the primitive; the event schema is the primitive's schema. |
| Event-source routing | A command property recognized as the key, or an explicit provider, supplies the event source; the concept's text form is the id. |
| Projection keys | A concept key is its value. |
| MongoDB | Stored as the BSON primitive. |
| Relational stores | Stored in a primitive column through a converter or codec. |
| Generated TypeScript proxies and OpenAPI | The primitive's client type; the concept name does not reach the client. Concept validators are not schema constraints. |
| Validation | Where the SDK has concept validators, the concept's validator runs wherever the concept appears in a validated command or query. |

In C#, Java and Kotlin, a value type that is not a concept but has its own JSON converter or serializer does not take its event schema from that converter: the schema describes the type's members. Keep the converter and declare the written shape on the type as `cratis-chronicle-record-event` (where installed) describes; do not remove the converter or reshape the payload. Other SDKs differ: Go refuses custom JSON or text marshalers on event payloads, so follow your language's record-event reference. A new value type that wraps one primitive is declared as a concept.

Which of these are automatic differs by SDK; each language reference states what is automatic, what needs registration and what is not supported. If a concept shows up as an object on the wire or in a document, the declaration or the serializer registration is wrong: fix that, never the consumer.

## Capability catalog

Every capability below exists in at least one SDK. Exact names, syntax, availability and the alternative where an SDK lacks it are in your language reference.

Declaring and using:

- **Concept declaration**: a type, record or module wrapping one primitive. Always the starting point.
- **Wrapped kind**: string, integer, floating point, boolean, UUID, and in some SDKs date, time and duration. Choose the narrowest kind that holds the domain value.
- **Event-source identity form**: a concept marked or derived as an event-source identity. Use it only for the value that addresses an event history.
- **Construct and read**: build from the primitive and read the wrapped value at the edges; the text form gives the value as a string for logs, keys and lookups.
- **Implicit conversion**: C#-only convenience to and from the primitive. Other SDKs construct and unwrap explicitly.
- **Optional value**: declare the concept itself nullable or optional; never wrap a nullable primitive, a collection or another concept.
- **Reserved value**: a named empty or not-set value, only when the domain reserves that backing value.

Wire and binding:

- **JSON**: the bare primitive in both directions, automatic in Arc and Chronicle. Custom serializer settings must keep the Cratis concept converters.
- **Standalone serialization**: the Fundamentals serializer support, where the SDK ships it, for code outside Arc and Chronicle. Never add it to the serializer Arc or Chronicle configures.
- **Route and query binding**: raw text into the concept; malformed text fails binding before the handler runs, so never parse it in the handler.
- **Collections and maps**: a list of concepts travels as a list of primitives; whether a concept may be a map key differs by SDK.

Commands and events:

- **Event-source routing**: an identity-typed property, a key marker or an explicit provider decides which value addresses the stream. Use the explicit provider when several properties qualify.
- **Compliance subject**: where the SDK separates it, a subject marker or provider names the person the event is about without changing the event source; otherwise the subject is the event source.
- **Missing required value**: an omitted non-optional concept is rejected before the handler where the SDK enforces it; otherwise declare the field required.

Validation:

- **Concept validator**: one validator per concept type that runs for every occurrence; the home of shared rules.
- **Skip for one member**: exclude the concept validator for one direct member of one owner when that owner applies a different rule.
- **Command- or query-only rules**: C#-only conditions on a rule. Elsewhere, put the rule in the owning command's or query's validator.
- **Client rules**: literal concept rules reach the generated client validators where the proxy generator supports it.

Protection:

- **Personal data**: mark the concept type so every carried value is encrypted per subject and erasable on request. Never on the event-source identity.
- **Operational secret**: encrypt a non-personal secret (API key, token) at rest, with a key per subject by default, or per namespace or global. Never combined with the personal-data marking, never on the event-source identity.
- **Kept off the causation chain**: command input values are recorded on the causation of the events they append; mark secrets as not audited so their values stay out.

Storage and client:

- **MongoDB**: the BSON primitive, through automatic registration or an explicit codec registry.
- **Relational**: a converter or codec per concept or per column, automatic where the SDK's database integration provides it.
- **Proxies and OpenAPI**: the primitive's client type; some generators have options for concepts that derive from other concepts.
- **Analyzers**: compile-time checks for concept declaration and usage mistakes, where the SDK ships them.

## Other Fundamentals value types

Fundamentals ships a few more small building blocks next to concepts. Availability differs by SDK: your language reference links to the detail for what its SDK ships. An item that neither the reference nor a skill named in this table covers is not available in that SDK; use the platform's own means. Reach for one only when the need in the table arises.

| Building block | Use it when | Behavior to rely on |
| --- | --- | --- |
| **Polymorphic member** | A member is declared as an interface or base type and must round-trip as its concrete type. | Each concrete type carries a stable identifier you assign, written to JSON as `_derivedTypeId`. Server and client must use the same identifier; renaming the type changes nothing, changing the identifier breaks stored and in-flight data. Where Arc and Chronicle support polymorphic members they apply this themselves; register it by hand only on a serializer you own. |
| **Map keyed by an object** | A map's key is a multi-field value rather than a primitive or a concept. | It travels as a JSON object whose property names are each key serialized as compact JSON text, never as a nested key object. Both sides must serialize keys with the same settings; the client reads it with a map type that compares keys by value. |
| **Date-only, time-only and duration values** | A value is a calendar date, a time of day or a length of time, not an instant. | They travel as text. Where the platform has no such type, the SDK ships a matching value type. |
| **Geospatial values** | A model holds a location, a path or an area. | Point, line and polygon (an outer ring plus optional holes) travel as GeoJSON geometry. Longitude comes first, then latitude. A line needs at least two points; a ring needs at least four and must end on its first point. |
| **Option and result types** | A value may be ordinarily absent, or failure is an expected outcome the caller must handle. | Return an explicit present-or-absent or success-or-failure value; throw for everything else. An option says only that a value is absent; use a result with a typed error when the caller must know why. In C# these are `Option<T>` and `Result<TResult, TError>` (or `Result<TError>` when there is no success value) from `Cratis.Monads`, taught in `cratis-engineering-csharp-conventions` (where installed). |
| **Name casing** | Code must spell a property or model name exactly as another Cratis service does. | One camel-case and Pascal-case rule shared by the SDKs: a name that starts with two capitals is left unchanged by camel casing. |
| **Storage naming policy** | A read model's storage name or member names must follow a convention. | The policy derives the storage name from the type and can rename members. Defaults differ by SDK, including whether the type name is pluralized: take them from your language reference or the host skill, never assume. The name must match where the read model is really stored; in a document store a mismatch reads an empty collection without an error. Hosts choose the policy on the Arc or Chronicle setup (`cratis-application-growth` (where installed), `cratis-arc-connect-storage` where installed). |

A **correlation id** (one id per unit of work, bound when the work starts) is taught in `cratis-observability` (where installed). Where an SDK's Fundamentals package has its own correlation type: C# (`CorrelationId` in `Cratis.Execution`), read the C# reference of `cratis-observability` (where installed); Java and Kotlin, read `references/<language>-primitives.md` (Correlation id); Go, read the Go reference of `cratis-fundamentals-telemetry` (where installed). How far the id propagates (thread, async flow, context value) differs by SDK.

## Changing a concept

- Renaming a concept type changes no stored data: its name is never persisted.
- Adopting a concept on an existing primitive property changes no stored event, document or column, provided the concept encodes as the same primitive in the same text format and adds no protection marking.
- Changing the wrapped type or its text format changes stored events, documents and columns: treat it as a schema change with a migration, and for events as a new event generation.
- Adding or removing a personal-data or encryption marking changes the event type's schema metadata and how new values are stored: make it a deliberate, reviewed change.

## Done when

- Every identity and domain value in the slice's commands, events, read models and queries is a concept.
- One value round-trips through each surface it crosses (HTTP, event store, database) and the encoded form is the primitive.
- Shared rules live in the concept's validator, or its constructor where the SDK has no concept validator, not repeated per command.
- Personal data and secrets are marked once, on the concept type where the SDK allows it.
