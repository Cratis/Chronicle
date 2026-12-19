<!-- cratis-ai-managed: skills/cratis-fundamentals-concept/references/csharp-serialization.md -->
# JSON and typed values in C#

## Contents

- Default path
- Host without Arc or Chronicle
- What the Cratis JSON defaults do
- Polymorphic members
- Dictionaries keyed by an object
- Geospatial values
- Concepts by reflection
- Custom converters
- Custom naming policy
- Failures

How Cratis Fundamentals writes concepts and the other typed values to JSON, and what to do when a model is polymorphic, keyed by an object or geospatial.

## Default path

In an Arc or Chronicle host there is nothing to set up: both serialize with the Cratis defaults, including every `[DerivedType]` class discovered in the application. Only code that calls `System.Text.Json` itself needs options, and it should use the ready-made instance:

```csharp
using System.Text.Json;
using Cratis.Json;

var json = JsonSerializer.Serialize(order, Globals.JsonSerializerOptions);
var roundTrippedOrder = JsonSerializer.Deserialize<Order>(json, Globals.JsonSerializerOptions)!;
```

A call without an options argument, `JsonSerializer.Serialize(order)`, uses the `System.Text.Json` defaults and nothing from Cratis or Arc, in any host: property names keep their C# casing, `null` properties are written, a concept becomes an object holding `Value`, and no `_derivedTypeId` is written. Nothing fails; the JSON is just a different shape from the application's HTTP surface. Pass options on every call.

`Globals.JsonSerializerOptions` is built once, on first use, against the discovered application types. To build it against another type universe, call `Globals.Configure(derivedTypes)` before the first read; a later call changes nothing.

Alternatives:

1. Inside an Arc host, when the JSON must match the HTTP surface, use the options Arc itself serializes with: inject `IOptions<ArcOptions>` and read `Value.JsonSerializerOptions`. `Globals.JsonSerializerOptions` is a separate instance and carries none of the converters or resolvers the application added to Arc's options.
2. For options you own, add the converters you need from the table below, with the derived-type factory after the others, as the defaults do.

## Host without Arc or Chronicle

A host that references only Fundamentals (a worker, a console tool) gets no registration at startup. Configure the boundaries you use: register type converters before binding text, and pass JSON options on every serialization call:

```csharp
using System.Text.Json;
using Cratis.Concepts;
using Cratis.Json;

// Text binding (configuration, TypeDescriptor): one ConceptAsTypeConverter<TConcept, TValue> per concept.
typeof(CustomerName).Assembly.RegisterTypeConvertersForConcepts();

// JSON: pass the Cratis defaults to every call.
var json = JsonSerializer.Serialize(new CustomerName("Ada"), Globals.JsonSerializerOptions); // "Ada"
var name = JsonSerializer.Deserialize<CustomerName>(json, Globals.JsonSerializerOptions)!;

public record CustomerName(string Value) : ConceptAs<string>(Value);
```

- `RegisterTypeConvertersForConcepts()` covers the concepts in that one assembly; call it for each assembly that declares concepts, or call it on an `ITypes` (`Cratis.Types`) to cover every discovered assembly.
- Without the JSON options a concept is written as an object holding `Value`, and a bare value fails to read. Without the type converters `TypeDescriptor` has no conversion from text to the concept, so configuration binding cannot produce it.
- For options you build yourself, add `new EnumerableConceptAsJsonConverterFactory()` and `new ConceptAsJsonConverterFactory()` to `Converters`.

## What the Cratis JSON defaults do

| Value | JSON | Converter (`Cratis.Json` unless noted) |
| --- | --- | --- |
| Property names | Camel case, except that a name starting with two capitals is left unchanged (`CustomerName` becomes `customerName`, `URLPath` stays `URLPath`) | `AcronymFriendlyJsonCamelCaseNamingPolicy.Instance` (`Cratis.Serialization`) |
| `null` properties | Omitted | `JsonIgnoreCondition.WhenWritingNull` |
| Concept | Its wrapped value | `ConceptAsJsonConverterFactory` |
| Collection of concepts | Array of wrapped values | `EnumerableConceptAsJsonConverterFactory` |
| Enum | Number when written. When read, a number must be an integer that fits the enum's backing type and must be a defined value; for a `[Flags]` enum, any combination of declared bits passes, so `1` passes when the only member is `Both = 3`. A string may be a case-insensitive name, comma-separated names or a number, and is not checked against the defined values, so `"99"` binds; check membership in a validator when it matters | `EnumConverterFactory` |
| Concept wrapping an enum | Number when written. When read, a number must be an integer that fits the enum's backing type but need not be a defined value. A string may be a member name (case-sensitive), comma-separated names, or a number (`"99"`), none checked against the defined values. A string that does not parse throws `ArgumentException` (`OverflowException` for a number out of range), not `JsonException`. Reject undefined values in the concept's validator | `ConceptAsJsonConverterFactory` |
| `DateOnly`, `TimeOnly` | ISO text (`2025-03-01`, `13:45:00.0000000`) | `DateOnlyJsonConverter`, `TimeOnlyJsonConverter` |
| `Uri` | Text | `UriJsonConverter` |
| `Type` | `Full.Type.Name, AssemblyName` | `TypeJsonConverter` |
| `Point`, `LineString`, `Polygon` | GeoJSON | `PointJsonConverter`, `LineStringJsonConverter`, `PolygonJsonConverter` |
| Dictionary with an object key | JSON object whose property names are the key as JSON text | `ComplexKeyDictionaryJsonConverterFactory` |
| Member declared as an interface or base class | Concrete object plus `_derivedTypeId` | `DerivedTypeJsonConverterFactory` (`Cratis.Serialization`) |

`DateOnly` also reads date-time text that the JSON reader itself accepts as ISO 8601, and keeps only the date as written, silently dropping the time and any offset: `2025-03-01T23:30:00+02:00` reads as `2025-03-01`. Any other text, including ISO-looking text the JSON reader rejects (for example one with more fractional-second digits than it allows), is parsed with the current culture, and when it carries an offset it is shifted to the machine's local time first, so the date can move by a day. Send ISO date-only text, and check upstream when a payload that carries a time must be rejected.

## Polymorphic members

When a member is declared as an interface or base class, mark each concrete class with `[DerivedType]` and a stable identifier. Nothing else is needed: the classes are discovered, the writer adds `_derivedTypeId`, and the reader uses it to pick the class.

```csharp
using Cratis.Serialization;

public interface IPaymentMethod
{
    decimal Amount { get; }
}

[DerivedType("credit-card")]
public record CreditCard(decimal Amount, string CardNumber) : IPaymentMethod;

[DerivedType("bank-transfer")]
public record BankTransfer(decimal Amount, string Iban) : IPaymentMethod;

public record Order(Guid Id, IPaymentMethod Payment);
```

```json
{ "id": "…", "payment": { "amount": 250, "cardNumber": "…", "_derivedTypeId": "credit-card" } }
```

Rules:

- The identifier is the stored contract. Keep it stable once data exists, and unique across the whole application, not only within one interface.
- The class must implement at least one interface outside the `System` namespaces. With exactly one, that interface is the target.
- With several, name the target: `[DerivedType("credit-card", typeof(IPaymentMethod))]`. The named target may be any interface or base class the marked class is assignable to, but not the class itself. Naming a base class does not lift the first rule: the class must still implement a non-system interface.
- Every non-system base class of the marked class is also a target, so a member declared as the base class resolves the same way.
- The attribute is not inherited; mark every concrete class.
- JSON without `_derivedTypeId` for such a member reads as `null`. The identifier may appear anywhere in the object.
- A TypeScript client uses the same identifier with `@derivedType`; keep the two in step.

For options of your own, pass the registry to the factory:

```csharp
options.Converters.Add(new DerivedTypeJsonConverterFactory(DerivedTypes.Instance));
```

`IDerivedTypes` is injectable where type discovery's convention bindings are registered, and exposes `TypesWithDerivatives`, `HasDerivatives(type)`, `IsDerivedType(type)`, `GetDerivedTypeFor(targetType, id)` and `GetTargetTypeFor(derivedType)`. For a registry over an explicit type universe, see `DerivedTypes.For(types)` in `cratis-fundamentals-type-discovery` (where installed).

## Dictionaries keyed by an object

A dictionary whose key is a record, class or struct is written as a JSON object whose property names are the key serialized to compact JSON, and read back to the same keys:

```csharp
public record PriceKey(string Sku, string Currency);

public record PriceList(IDictionary<PriceKey, decimal> Prices);
```

```json
{ "prices": { "{\"sku\":\"A-100\",\"currency\":\"EUR\"}": 12.5 } }
```

- Keys that `System.Text.Json` already handles are left to it: primitives, enums, `string`, `Guid`, `decimal`, `Uri`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, and their nullable forms.
- The key type needs value equality (a record, or `Equals` and `GetHashCode`), otherwise a read-back key never matches a lookup.
- Declare the member as `IDictionary<TKey, TValue>` (read back as a `Dictionary<TKey, TValue>`) or as a concrete dictionary class with a public parameterless constructor. `IReadOnlyDictionary<TKey, TValue>`, other dictionary interfaces and abstract dictionary classes do not round-trip with an object key.

## Geospatial values

`Cratis.Geospatial` has four records, longitude first:

| Type | Shape | JSON |
| --- | --- | --- |
| `Point(double Longitude, double Latitude)` | One position | `{"type":"Point","coordinates":[lon,lat]}` |
| `LineString(Point[] Coordinates)` | At least 2 points | `{"type":"LineString","coordinates":[[lon,lat],…]}` |
| `LinearRing(Point[] Coordinates)` | At least 4 points, first equal to last | Used only inside a polygon |
| `Polygon(LinearRing Shell, LinearRing[] Holes)` | Outer ring, then holes | `{"type":"Polygon","coordinates":[[shell…],[hole…]]}` |

```csharp
using Cratis.Geospatial;

var depot = new Point(10.7522, 59.9139);
var route = new LineString([depot, new Point(10.3951, 63.4305)]);
```

The records do not validate on construction. The point counts, the closed ring and the `type` value are checked when JSON is read, and a violation throws `JsonException`. For how a store persists them, see the storage skills.

## Concepts by reflection

For generic infrastructure that meets a concept only as `object` or `Type` (`Cratis.Concepts`):

| Member | Use |
| --- | --- |
| `type.IsConcept()`, `instance.IsConcept()` | Whether the type derives from `ConceptAs<T>` |
| `type.GetConceptValueType()` | The wrapped type `T` |
| `instance.GetConceptValue()` | The wrapped value |
| `ConceptFactory.CreateConceptInstance(type, value)` | Build a concept from a raw value, converting it to `T` first |
| `types.RegisterTypeConvertersForConcepts()`, `assembly.RegisterTypeConvertersForConcepts()` | Register a `TypeConverter` per concept so it binds from text. Arc and Chronicle already do this; call it only in a host that uses neither |
| `Cratis.Conversion.TypeConverters.Register()` | Register text `TypeConverter`s for `DateOnly` and `TimeOnly` |
| `"text".ParseTo(type)` | Turn text into a primitive or a concept |
| `Cratis.Types.TypeConversion.Convert(type, value)` | The loose converter that `CreateConceptInstance` applies to the raw value: turn it into the primitive type `type`, unwrapping a concept first |

Application code should use the concept's own constructor and `Value` instead.

The loose conversions hide bad input, so keep them in infrastructure and never use them to read an identity or a date from untrusted input:

- `ParseTo` turns text that is not a GUID into `Guid.Empty` (or a concept wrapping it) without an error. Every other target goes through `Convert.ChangeType` with the current culture, so it converts only to the targets that method supports for text; a target such as `DateOnly`, `TimeOnly`, `DateTimeOffset` or `TimeSpan` throws `InvalidCastException`.
- `TypeConversion.Convert`, and therefore `CreateConceptInstance`, first unwraps a concept and turns a `JsonElement` it cannot read as the target type into its text. When the target is `Guid`, a remaining value that is neither a GUID, text nor a byte array becomes `Guid.Empty`, while text that is not a GUID throws `FormatException`. Text that does not parse as `DateTimeOffset`, `DateOnly`, `TimeOnly` or `TimeSpan` becomes that type's default value.
- `Convert` returns `null` for a `null` value; `CreateConceptInstance` throws `ArgumentNullException` instead.

When the input is untrusted, parse it yourself (`Guid.TryParse`, `DateOnly.TryParseExact`) and construct the concept from the result.

## Custom converters

Edge cases; the defaults above cover concepts, enums, polymorphic members and object-keyed dictionaries without any of these.

- **Text binding for a value type of your own that is not a concept:** derive from `StringTypeConverterBase<T>` (`Cratis.Conversion`), implement `Parse(string)` and `ToString(T)`, and attach it with `[TypeConverter(typeof(PeriodTypeConverter))]` on the type, or with `TypeDescriptor.AddAttributes(typeof(Period), new TypeConverterAttribute(typeof(PeriodTypeConverter)))` at startup for a type you do not own. A concept never needs this.
- **A dictionary key with its own text form, in JSON you write and read yourself:** derive from `DictionaryJsonConverter<TKey, TValue>` (`Cratis.Json`), override `GetKeyFromString`, and override `GetKeyString` unless the key's `ToString()` is that text. It converts a member declared exactly as `IDictionary<TKey, TValue>`; attach it to that member with `[JsonConverter(typeof(...))]`. Give the key a delimiter that cannot occur inside a component and split on it when reading; slicing at fixed positions misreads a value wider than expected. Do not use it on commands, queries, events or read models: a key text of your own is known only to your converter, and no client reads it back as the key type. There, rely on the default in Dictionaries keyed by an object only where the serializer uses the full Cratis defaults and every client reads keys written as JSON text; anywhere else, such as an ASP.NET minimal API endpoint, which gets the concept converters but not the object-key one, expose a list of key and value pairs instead.

  ```csharp
  using System.Globalization;
  using System.Text.Json.Serialization;
  using Cratis.Json;

  public readonly record struct Period(int Year, int Month)
  {
      public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Year}/{Month:D2}");
  }

  public class RevenueByPeriodConverter : DictionaryJsonConverter<Period, decimal>
  {
      protected override Period GetKeyFromString(string key)
      {
          var parts = key.Split('/');
          return new(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
      }
  }

  public record RevenueReport([property: JsonConverter(typeof(RevenueByPeriodConverter))] IDictionary<Period, decimal> Revenue);
  ```

- **`TypeWithObjectPropertiesJsonConverter<T>`** (with `TypeWithObjectPropertiesJsonConverterFactory<TConverter, T>`) is infrastructure for a type with `object`-typed properties, named by its `ObjectProperties` override. It writes .NET type names into the JSON: `_type` for the object, and `_<name>Type` for each listed property that is serialized and not `null`, where `<name>` is the camel-cased property name. Reading resolves types from those names: an object without `_type`, or whose `_type` no longer resolves, reads as `null`, and a listed property whose tag is missing or no longer resolves is not restored to its original type; it keeps whatever the serializer reads for an `object` member, typically a `JsonElement`. Never use it for JSON from an untrusted source or for a contract a client reads, and expect a renamed or moved type to break stored data. For application models, type the member as an interface and use `[DerivedType]`.
- **`ICanCreateEnumConverters`** is implemented by the generated type discovery provider when the compilation has enums to generate converters for. Where dynamic code is unavailable (Native AOT), the enum converter factory asks it for the converter first, and constructs one through reflection only when the provider has none for that enum. Application code never implements or calls it.

## Custom naming policy

The naming policy names read-model containers and their properties. Which policy to use and where to set it is in `cratis-application-growth` (where installed), `references/csharp.md`, "Naming policy": in an Arc or Chronicle host it is set on their builders. Only the shape of a policy of your own is described here.

```csharp
using System.Text.Json;
using Cratis.Serialization;

public class SnakeCaseNamingPolicy : NamingPolicy
{
    public override JsonNamingPolicy? JsonPropertyNamingPolicy => JsonNamingPolicy.SnakeCaseLower;

    protected override string GetReadModelNameImplementation(Type readModelType) =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(readModelType.Name);

    protected override string GetPropertyNameImplementation(string name) =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
}
```

- Derive from `NamingPolicy` (`Cratis.Serialization`) and override the three members above. The base returns the name from `[ReadModelName]` (`Cratis.ReadModels`) when the attribute is applied directly to the type, and calls `GetReadModelNameImplementation` when neither the type nor a base class has it. Put the attribute on each read model class itself: a class that only inherits it from a base class makes `GetReadModelName` throw `NullReferenceException`.
- Implement `INamingPolicy` directly only when `[ReadModelName]` must not take precedence; then `GetReadModelName` and `GetPropertyName` are yours to implement in full.
- `services.AddDefaultNamingPolicy()`, `AddCamelCaseNamingPolicy()`, `AddNamespaceNamingPolicy(...)` and `AddNamingPolicy<T>()` register a singleton `INamingPolicy` for services of your own to inject in a host that uses neither Arc nor Chronicle. They do not set the policy of the Chronicle or Arc MongoDB builders; in such a host set it on the builder.

## Failures

| Exception | Cause | Fix |
| --- | --- | --- |
| `AmbiguousDerivedTypeIdentifiers` | Two `[DerivedType]` classes share an identifier | Give each a unique identifier |
| `AmbiguousTargetTypeForDerivedType` | The class has several non-system interfaces and no target | Pass the target type to the attribute |
| `MissingTargetTypeForDerivedType` | The class implements no non-system interface, even when the attribute names a base class as target | Implement an interface of your own on the class |
| `TargetTypeMismatchForDerivedType` | The named target is the class itself, or a type the class is not assignable to | Name an interface the class implements or a base class it derives from |
| `MissingDerivedTypeForTargetType` | JSON carries an identifier no class registers for that member type | Restore the identifier, or keep a class for retired data |
| `UnsupportedConceptValueType` (a `JsonException`) | A JSON number arrived for a concept whose wrapped type is not numeric | Send the wrapped type's JSON form |
| `TypeIsNotAConcept` | A concept helper was given a type that does not derive from `ConceptAs<T>` | Check `IsConcept()` first |
| `JsonException` | A malformed enum, date, time or geospatial value | Fix the payload; Arc reports it as a malformed request |

The first four are thrown when the registry is first built, so one bad class fails every serialization that involves derived types, typically at startup.
