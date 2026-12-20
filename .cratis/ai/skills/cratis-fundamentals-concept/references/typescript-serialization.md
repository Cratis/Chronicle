<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/typescript-serialization.md -->
# Typed models and JSON in TypeScript

## Contents

- Default path
- Compiler setup
- Declaring fields
- Value types
- Polymorphic members
- Maps keyed by an object
- Geospatial values
- Custom converters
- Selecting a property with a callback
- Failures

How `@cratis/fundamentals` turns JSON into class instances and back: field metadata, the value types it ships, polymorphic members, maps keyed by an object and geospatial shapes.

## Default path

TypeScript types are erased at run time, so every member that must come back as something other than plain JSON is declared with `@field`. Arc's generated proxies and its command, query and store pipelines read the same metadata; calling `JsonSerializer` yourself is for standalone code.

```typescript
import { field, Guid, JsonSerializer } from '@cratis/fundamentals';

export class OrderLine {
    @field(String) sku!: string;
    @field(Number) quantity!: number;
}

export class Order {
    @field(Guid) id!: Guid;
    @field(Date) placed!: Date;
    @field(Array, { genericArguments: [OrderLine] }) lines!: OrderLine[];
}

const order = JsonSerializer.deserialize(Order, json);
const text = JsonSerializer.serialize(order);
```

| Method | Use |
| --- | --- |
| `JsonSerializer.serialize(value)` | Instance to JSON text |
| `JsonSerializer.deserialize(Type, json)` | JSON text to one instance |
| `JsonSerializer.deserializeArray(Type, json)` | JSON text holding an array |
| `JsonSerializer.deserializeFromInstance(Type, parsed)` | An already parsed object to one instance |
| `JsonSerializer.deserializeArrayFromInstance(Type, parsed)` | An already parsed array |

Reading rules:

- The target class is created with `new Type()` and no arguments, so it needs a parameterless constructor.
- Only `@field` members are read. Other properties of the JSON are dropped, except when the target type is `Object`.
- A member that is absent from the JSON keeps whatever the constructor or a field initializer gave it (unset when there is none); an absent array member becomes `[]`; an explicit `null` overrides a default and stays `null`.
- Writing includes every own property of the instance, declared with `@field` or not.

## Compiler setup

`@field` and `@derivedType` work with both decorator modes and need neither `emitDecoratorMetadata` nor a `reflect-metadata` import.

- Legacy decorators: `"experimentalDecorators": true`.
- Standard decorators: leave `experimentalDecorators` off. When Babel compiles the classes (as in Expo and React Native), enable standard decorators in Babel's decorators plugin as [its documentation](https://babeljs.io/docs/babel-plugin-proposal-decorators) describes.

A field decorator on a static, private or symbol-named member throws `TypeError`.

## Declaring fields

| Member | Declaration |
| --- | --- |
| Primitive | `@field(String)`, `@field(Number)`, `@field(Boolean)` |
| Shipped value type | `@field(Guid)`, `@field(Date)`, `@field(DateOnly)`, `@field(TimeOnly)`, `@field(TimeSpan)` |
| Concept | `@field(CustomerName)` |
| Nested class | `@field(Address)` |
| Array | `@field(OrderLine, { enumerable: true })` (positional `@field(OrderLine, true)`) or `@field(Array, { genericArguments: [OrderLine] })`; both forms read each element as the item type |
| Polymorphic member | `@field(Object, { derivatives: [CreditCard, BankTransfer] })` |
| Polymorphic array | `@field(Object, { enumerable: true, derivatives: [CreditCard, BankTransfer] })` |
| Map keyed by an object | `@field(ValueMap, { genericArguments: [PriceKey, Number] })` |

The second argument is an options object with `enumerable`, `derivatives` and `genericArguments`. The positional form `field(type, enumerable, derivatives, genericArguments)` is equivalent.

A subclass inherits the fields of its base classes, and a member it redeclares replaces the inherited declaration for that subclass only. `Fields.getFieldsForType(Type)` returns the resulting list, each entry with `name`, `type`, `enumerable`, `derivatives` and `genericArguments`.

## Value types

All travel as text. Each has a `toJSON()` that returns that text, so plain `JSON.stringify` (and a `fetch` body) writes the text. Plain `JSON.parse` or `response.json()` leaves a string; rebuild the instance with the type's `parse` (`new Date(text)` for `Date`), or declare a typed `@field` member and read it through `JsonSerializer` or Arc. `Date` is the JavaScript built-in and is not imported; the others are exported from `@cratis/fundamentals`. Import everything from the package root; the `/json` and `/geospatial` subpaths expose the same converters and shapes.

| Type | Create | JSON text | Notes |
| --- | --- | --- | --- |
| `Guid` | `Guid.parse(text)`, `Guid.as(textOrGuid)` | Canonical UUID | `Guid.empty`, `Guid.isGuid(text)`, `equals(other)`, `toString()`. `Guid.create()` uses `Math.random()`: never use it for an identity |
| `Date` | `new Date(...)` | ISO instant | Built-in global; compare with `getTime()` |
| `DateOnly` | `DateOnly.from(year, month, day)`, `DateOnly.parse('2025-03-01')`, `DateOnly.fromDate(date)` | `yyyy-MM-dd` | `year`, `month` (1 to 12), `day`, `toDate()`, `equals(other)`. `fromDate` and `toDate` use the local time zone |
| `TimeOnly` | `TimeOnly.from(hour, minute, second?, millisecond?)`, `TimeOnly.parse('13:45:00')` | `HH:mm:ss`, with a fraction when there is one | `hour`, `minute`, `second`, `millisecond`, `equals(other)` |
| `TimeSpan` | `TimeSpan.parse('1.02:30:00')` | `[-][d.]hh:mm:ss[.fffffff]` | Components and totals (below). Create one only by parsing. No `equals`: compare `ticks` |

Never compare these with `===`: two instances with the same value are different objects. Use `equals` on `Guid`, `DateOnly` and `TimeOnly`, `getTime()` on `Date` and `ticks` on `TimeSpan`.

- **`DateOnly.parse` validates, `DateOnly.from` does not.** `parse` throws on text that is not `yyyy-MM-dd` and on a date that does not exist (month 13, 30 February, 29 February outside a leap year). `from(year, month, day)` and `fromDate` store what they are given, so `DateOnly.from(2025, 2, 30)` succeeds and serializes as `2025-02-30`, which the backend then rejects. Build a `DateOnly` from typed or picked text with `parse` inside a `try`, from a picker's `Date` with `fromDate`, and reserve `from` for parts already known to be a real date. Declare a calendar date on a contract as `@field(DateOnly)`; it needs no concept wrapper to travel correctly.
- **`Guid.equals(other)`** compares canonical text: a `Guid` is used as-is, any other argument is converted with `toString()`, so GUID text matches and non-GUID text returns `false`. It throws on `null` or `undefined`, so guard nullable values first. The parameter is typed `object`, so turn text you hold into a `Guid` with `Guid.as(text)` (or declare a typed `@field(Guid)` member) before comparing. `Guid.as` and `Guid.parse` throw on non-GUID text, so check untrusted text with `Guid.isGuid` first.
- **`TimeSpan` components and totals:** `days`, `hours`, `minutes`, `seconds` (and `milliseconds`, `microseconds`, `nanoseconds`) are components: `hours` is 0 to 23 and whole days sit in `days`. Components other than `days` are unsigned, so read the sign from `ticks` or a total. `ticks`, `totalDays`, `totalHours`, `totalMinutes`, `totalSeconds` and the other totals are signed aggregates, so compare and threshold on them. `parse` rejects hours above 23 and minutes or seconds above 59, so a duration of a day or more is written with a day part (`1.02:30:00`).
- **`TimeSpan` fields are plain and writable:** assigning one recalculates nothing, and the text (`toString()`, `toJSON()`) is formatted from `ticks`. Build a changed duration by parsing new text, never by assigning a field.
- **A value type of your own:** `IEquatable` (exported from `@cratis/fundamentals`) declares `equals(other: object): boolean`; `Guid` implements it. Implement it on a value type of your own that needs value equality. Nothing calls `equals` for you: `===`, `Array.includes`, `Set`, `Map` and `ValueMap` do not use it, so call it explicitly.

## Polymorphic members

When a member can hold several classes, give each class a stable identifier with `@derivedType`. The writer adds `_derivedTypeId` to the object and the reader uses it to choose the class.

```typescript
import { derivedType, field, JsonSerializer } from '@cratis/fundamentals';

export interface PaymentMethod { amount: number; }

@derivedType('credit-card')
export class CreditCard implements PaymentMethod {
    @field(Number) amount!: number;
    @field(String) cardNumber!: string;
}

@derivedType('bank-transfer')
export class BankTransfer implements PaymentMethod {
    @field(Number) amount!: number;
    @field(String) iban!: string;
}

export class Order {
    @field(Object, { derivatives: [CreditCard, BankTransfer] })
    payment!: PaymentMethod;
}
```

- An interface has no run-time presence, so list the candidates in `derivatives`.
- When the member is declared as a base class, `@field(BaseClass)` is enough: every `@derivedType` subclass registers itself against its base classes when its module loads. Import the modules that define the subclasses before reading.
- The identifier is the contract with the backend: use the same text as the C# `[DerivedType]`, keep it stable, and keep it unique per base.
- An identifier that matches no candidate does not fail: the member is read as the declared field type and keeps its `_derivedTypeId`.
- Only members are resolved. Reading the root with `JsonSerializer.deserialize(Base, json)` creates a `Base`; pick the class yourself for a polymorphic root.
- `@derivedType` only names the class; its members still need `@field`.

## Maps keyed by an object

A backend dictionary whose key is an object arrives as a JSON object whose property names are the key as JSON text. `ValueMap<TKey, TValue>` reads it back and looks keys up by value, not by reference.

```typescript
import { field, ValueMap } from '@cratis/fundamentals';

export class PriceKey {
    @field(String) sku!: string;
    @field(String) currency!: string;
}

export class PriceList {
    @field(ValueMap, { genericArguments: [PriceKey, Number] })
    prices!: ValueMap<PriceKey, number>;
}

const key = new PriceKey();
key.sku = 'A-100';
key.currency = 'EUR';
const price = priceList.prices.get(key);
```

| Member | Behavior |
| --- | --- |
| `set(key, value)` | Adds, or replaces the entry whose key is equal; returns the map |
| `get(key)` | The value, or `undefined` |
| `entries()` | Iterates `[key, value]` pairs in insertion order |

Every `get` and `set` checks the stored keys in insertion order and uses the first one that equals the given key: strictly equal (`===`), or else, for two objects, the same `JSON.stringify` text. When either of two `Date` keys was read from text with nonzero digits finer than a millisecond, they match only if both have the same instant and the same extra digits, so a `Date` you create never matches such a key; reuse the key from `entries()`. It is not a deep-equality map:

- Decorate every key member with `@field`. Reading fills only declared fields (and keeps any `_derivedTypeId`), so keys that differ only in undecorated members read back equal.
- Property order is part of the text. Build a lookup key the way reading does: create it with `new` so the class's initializers run, then assign its members in declared order. Or reuse a key from `entries()`.
- A member that is `undefined` or absent writes no text; a .NET key omits a `null` member only when its serializer options do, as the Cratis defaults do. Reading leaves an absent member at what the constructor or its initializer gives it, except that an absent array member becomes `[]`; a member that is `null` in the text stays `null`. Give each member of a lookup key the value the read key has: leave an absent member unassigned, set an absent array member to `[]`, and set `null` only where the stored key holds `null`. Or reuse a key from `entries()`.
- Keys are stored by reference, not copied. Changing a key taken from `entries()` changes which lookups find its entry. There is no delete: to re-key an entry, build a new map.
- Without `genericArguments` the map is read back empty.

## Geospatial values

Import from `@cratis/fundamentals/geospatial` (also exported from the package root). Longitude comes first.

| Type | Construct | JSON |
| --- | --- | --- |
| `Point` | `new Point(longitude, latitude)` | `{"type":"Point","coordinates":[lon,lat]}` |
| `LineString` | `new LineString(points)`, at least 2 points | `{"type":"LineString","coordinates":[[lon,lat],…]}` |
| `LinearRing` | `new LinearRing(points)`, at least 4 points, the last repeating the first | Used only inside a polygon |
| `Polygon` | `new Polygon(shell, holes?)` | `{"type":"Polygon","coordinates":[[shell…],[hole…]]}` |

Declare a member with `@field(Point)`, `@field(LineString)` or `@field(Polygon)`. `LineString` and `LinearRing` throw from the constructor when they have too few points; closing the ring is your responsibility, and the backend rejects an open one.

## Custom converters

To give a class of your own a non-object JSON form, extend `JsonConverter<T>` and register one instance at startup:

```typescript
import { Constructor, JsonConverter, JsonSerializer } from '@cratis/fundamentals';

class MoneyJsonConverter extends JsonConverter<Money> {
    get type(): Constructor<Money> { return Money; }
    read(value: string): Money { return Money.parse(value); }
    write(value: Money): string { return value.toString(); }
}

JsonSerializer.registerConverter(new MoneyJsonConverter());
```

A converter is chosen by exact type, and registering one for a type that already has one replaces it. Converters for the value types and geospatial shapes above are registered already. A concept is never offered to a converter: it is unwrapped to its value first.

## Selecting a property with a callback

Edge case, for a component or helper of your own that lets the caller name a field. Default to a string when the path is fixed.

`PropertyAccessor<T>` is the type of a callback from an instance to one of its properties: `(instance: T) => any`. It checks the property names the caller writes, not the property's type. To learn which property the callback reads, call it with a proxy and read the path from the handler:

```typescript
import { PropertyPathResolverProxyHandler } from '@cratis/fundamentals';
import type { PropertyAccessor } from '@cratis/fundamentals';

interface Customer {
    name: string;
}

interface Invoice {
    customer: Customer;
}

export function pathOf<T>(accessor: PropertyAccessor<T>): string {
    const handler = new PropertyPathResolverProxyHandler();
    accessor(new Proxy({}, handler) as T);
    return handler.path;
}

pathOf<Invoice>(invoice => invoice.customer.name); // 'customer.name'
```

- `handler.path` is the dotted path, `handler.segments` the names in order and `handler.property` the first name (`customer` above); take the last entry of `segments` for the leaf name.
- Create a new handler for every callback: segments accumulate on the handler.
- The callback must be a plain chain of property reads. The proxy holds no values, so a callback that computes, calls a method or branches on a value does not give a usable path.

## Failures

| Symptom | Cause | Fix |
| --- | --- | --- |
| A member is a plain object or a string instead of a class instance | No `@field`, or the wrong type in it | Declare the member with its run-time type |
| A polymorphic member comes back as the base type | The subclass module was not imported, the identifier differs from the backend's, or `derivatives` omits it | Import it, align the identifier, or list it |
| `Derived type identifier '…' is already registered for '…'` | Two different classes use one identifier under the same base | Give each a unique identifier |
| `Not a Guid.`, `Invalid DateOnly format`, `Invalid TimeOnly format`, `Invalid TimeSpan format` | The text is not the wire format in the Value types table | Fix the payload or the declared type |
| `Invalid DateOnly: … is out of range` | The text has the right format but names a date that does not exist | Fix the value; validate input before parsing |
| A `ValueMap` lookup returns `undefined` for a key that exists, or another key's value | The lookup key's members are in a different order, a member differs from what reading gives it (`null` versus absent, or an array member unset instead of `[]`), a read `Date` key kept sub-millisecond digits, a stored key was changed after insertion, or the key class has no `@field` members | Decorate every key member with `@field`; create lookup keys with `new`, assign members in declared order, give each member the value the read key has (absent stays unassigned, an absent array is `[]`, `null` only where the stored key is `null`), or reuse a key from `entries()`; never change a stored key |
| A console warning at load about more than one copy of the package | The package was loaded twice: two installs (even of the same release), or one install reached as both ESM and CommonJS. Converters registered on one copy do not reach the other | Deduplicate the dependency and load it through one module format |
