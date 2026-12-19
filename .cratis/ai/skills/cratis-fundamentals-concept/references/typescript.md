<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/typescript.md -->
# Concepts in TypeScript

## Contents

- Declare
- Event-source identity
- How it travels
- Standalone serialization
- Validation
- Protected values
- Gaps

## Declare

A concept is a class extending `ConceptAs<T>` from `@cratis/fundamentals`, with a static `valueType` naming the wrapped runtime type: `String`, `Number`, `Boolean`, `Guid`, `Date`, `DateOnly`, `TimeOnly` or `TimeSpan`. TypeScript erases the generic argument, so `valueType` is the only runtime record of it. Arc requires it on every concept, string-backed ones included, and throws when a concept field lacks it.

```typescript
import { randomUUID } from 'node:crypto';
import { ConceptAs, Guid } from '@cratis/fundamentals';

export class CustomerId extends ConceptAs<Guid> {
    static readonly valueType = Guid;
    static create(): CustomerId { return new CustomerId(Guid.parse(randomUUID())); }
}

export class CustomerName extends ConceptAs<string> {
    static readonly valueType = String;
}
```

Never generate an identity with `Guid.create()`: it draws from `Math.random()`. Generation strategies are in `cratis-fundamentals-name-value` (where installed).

Read the wrapped value with `.value` or `valueOf()`; `toString()` returns its text (`String(value)`), which for a `Guid` is the canonical string. Declare every concept member with `@field(CustomerName)`, and a list of concepts with `@field(Array, { genericArguments: [CustomerName] })`, so Arc, Chronicle and the stores know its runtime type.

```typescript
@command()
export class RegisterCustomer {
    @key() @field(CustomerId) id!: CustomerId;
    @field(CustomerName) name!: CustomerName;
}
```

Outside Arc commands, Fundamentals also supports exporting `type CustomerName = CustomerNameConcept | string` so callers may assign either; it is an assignment convenience, not nominal type safety. Pass the class, never the union, to `@field`.

## Event-source identity

There is no event-source concept type: the identity is whichever command member Arc resolves. The event source is, in order: the value the handler returns through `eventSourceIdResponse(...)`, the command's `getEventSourceId()`, its `getKey()` or else its `@key()` member, and otherwise a new random UUID. A concept wrapping a primitive or a `Guid` is accepted and its text becomes the id; any other object throws.

`@subject()` (from `@cratis/chronicle`) or a `getSubject()` method sets only the compliance subject, the person the event's personal data belongs to. It does not route events; without it the subject is the event source.

## How it travels

| Surface | Behavior |
| --- | --- |
| JSON over HTTP | A `@field(Concept)` member is decoded from and encoded to the bare value; an invalid UUID fails binding with a `malformedRequest` result. |
| OpenAPI | A concept is described as the value it wraps; concept validators are not schema constraints. |
| Chronicle events | Event content is the bare value. A reactor receives the parsed JSON, so a concept property arrives as its primitive, not as a concept instance. |
| MongoDB | A concept is stored as its wrapped value (a `Guid` as standard UUID binary) and rebuilt as the concept class on read. |
| SQL (Drizzle) | Declare the column with `conceptCodec(Type, kind, dialect)` from `@cratis/arc.drizzle`, wrapped in `pgColumn`, `mysqlColumn` or `sqliteColumn`. `ConceptCodecKind.String` is `text`; `ConceptCodecKind.Number` is a finite double; `ConceptCodecKind.Guid` is the dialect's UUID column (`uuid`, `char(36)` or `text`). The kind must match `valueType`. For an indexed or key MySQL string column pass a fourth argument, the `varchar` length (1 to 65535). |
| Generated proxies | A concept extending `ConceptAs<T>` directly is generated as its value type (`Guid` for a `Guid` concept, which travels as text). A concept extending another concept or a generic intermediate class becomes an empty model class unless you pass `--scalar-concept-subclasses` (programmatic `scalarConceptSubclasses: true`). |

## Standalone serialization

Outside Arc, `JsonSerializer.serialize(instance)` and `JsonSerializer.deserialize(Type, json)` (and `deserializeArray`) from `@cratis/fundamentals` convert typed models. A concept is written as its inner value wherever it is reached, in arrays and map values too. Reading rebuilds a concept instance only from the `@field` metadata of the declaring class, or when the concept is the target type; with `valueType` the inner value is converted first (a `Guid` from its text), without it the raw JSON value is wrapped as is, so a UUID stays a string.

`JsonSerializer.registerConverter` never reaches a concept, which is always unwrapped first; register a converter for the wrapped type instead.

For `@field` declarations, the shipped value types (`Guid`, `DateOnly`, `TimeOnly`, `TimeSpan`), polymorphic members (`@derivedType`), `ValueMap`, geospatial values and custom converters, read [Typed models and JSON](typescript-serialization.md).

Keep one resolved copy of `@cratis/fundamentals`. A second copy is reported once at load. Values still cross the boundary, because concepts are recognized by a type key, but `instanceof` against the other copy's classes is false and a converter registered on one copy does not reach the other.

## Validation

```typescript
import { ConceptValidator, validator } from '@cratis/arc.core';

@validator(CustomerName)
export class CustomerNameValidator extends ConceptValidator<CustomerName> {
    constructor() {
        super();
        this.ruleFor(name => name.value).notEmpty();
    }
}
```

Arc runs it on every `CustomerName` in commands, query arguments and nested models, arrays included. `.ignoreConceptRules()` on an owner's rule chain skips the concept validator for that direct member only.

## Protected values

- Personal data: `@pii()` (from `@cratis/chronicle`) on the concept class; every event field of that type is personal data.
- An operational secret: `@encrypted()` on the concept class, with `EncryptionScope.Namespace` or `EncryptionScope.Global` as the first argument when one key should be shared.
- A command input that must not reach the causation chain: `@notAudited()` (from `@cratis/arc.chronicle`) on the command field; it is a field decorator, not a class decorator.
- `@pii()` and `@encrypted()` on the `eventSourceId` property throw.

## Gaps

- No implicit conversion: construct with `new CustomerName(text)` and read `.value`.
- No event-source concept type; see Event-source identity.
- No Cratis identity generator; see `cratis-fundamentals-name-value` (where installed).
- A concept used as a map or set key in client code must be keyed by `.toString()`, because two instances with the same value are different objects.
