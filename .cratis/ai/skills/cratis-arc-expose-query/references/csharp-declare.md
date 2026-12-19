<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/csharp-declare.md -->
# Declare an Arc query in C#

## Contents

- Declare a read model and its queries
- Method requirements
- Return shapes
- Arguments and injected services


## Declare a read model and its queries

In an ASP.NET Core Arc host, reference `Cratis.Arc.MongoDB` for this example and configure its database. Import `Cratis.Arc`. Before building the app call `builder.AddCratisArc(configureBuilder: arc => arc.WithMongoDB());`; on the built app call `app.UseCratisArc();`. Enable WebSockets before that call if serving live queries. Other providers only need to supply the dependencies the query actually requests.

A read model is a type marked `[ReadModel]`. Each public static method that returns the read model, a collection of it, or a supported wrapper becomes a query. The data source and any other service arrive as method parameters.

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cratis.Concepts;
using System.Reactive.Subjects;
using Cratis.Arc.Queries.ModelBound;
using MongoDB.Driver;

namespace Parking.Permits.Listing;

public record PermitId(Guid Value) : ConceptAs<Guid>(Value);
public record ZoneName(string Value) : ConceptAs<string>(Value);

[ReadModel]
public record ParkingPermit(PermitId Id, ZoneName Zone, DateOnly ValidUntil)
{
    public static IQueryable<ParkingPermit> AllPermits(IMongoCollection<ParkingPermit> collection) =>
        collection.AsQueryable().OrderBy(permit => permit.Id);

    public static Task<ParkingPermit?> PermitById(PermitId id, IMongoCollection<ParkingPermit> collection) =>
        collection.FindByIdAsync(id);

    public static ISubject<IEnumerable<ParkingPermit>> PermitsInZone(ZoneName zone, IMongoCollection<ParkingPermit> collection) =>
        collection.Observe(permit => permit.Zone == zone);
}
```

With the host's default route settings this maps `GET /api/parking/permits/listing/all-permits`, `.../permit-by-id?id=<value>` and `.../permits-in-zone?zone=<value>`. The route is the API prefix, the namespace segments in kebab case (minus the segments the host skips), and the method name in kebab case.

## Method requirements

- The declaring type has `[ReadModel]`.
- The method is `public static` and non-generic. Internal and private methods are never exposed.
- The method returns the declaring read model in one of the supported shapes.
- The method has no parameter of the read model's own type (nullable or not). Such a method is a fold or helper, never a query.
- The method name is unique among the read model's queries. The name, not the parameter list, identifies the query, so do not overload.

The read-model type itself may be `internal`; its query methods must still be `public`.

Every eligible method is a query by convention. When the type also holds query-shaped helpers that must stay private to the server, switch to explicit selection:

```csharp
[ReadModel(RequireQueryAttribute = true)]
public record ParkingPermit(PermitId Id, ZoneName Zone, DateOnly ValidUntil)
{
    [Query]
    public static IQueryable<ParkingPermit> AllPermits(IMongoCollection<ParkingPermit> collection) =>
        collection.AsQueryable();

    public static ParkingPermit Blank() => new(new PermitId(Guid.Empty), new ZoneName(string.Empty), default);
}
```

A marked method must be an ordinary method with value parameters (no `ref` or `out`); an invalid marker is an invalid declaration, not a way to expose an unsupported result. Adding `[Query]` to one method without `RequireQueryAttribute = true` does not hide its siblings. Under explicit selection, two marked methods with the same name are an error: rename one, or remove its marker and keep it as a helper.

The nearest `[ReadModel]` supplies the setting: the type's own declaration, shared by all its partial declarations, otherwise the closest base type's. A derived type without its own `[ReadModel]` therefore inherits explicit selection, and one with its own `[ReadModel]` starts again from the default. A nested type does not inherit it from its enclosing type; set it on each type that needs it.

## Return shapes

| Declared return type | Result |
| --- | --- |
| `T` or `T?` | One model. `null` is a successful empty answer, not a 404. |
| `IEnumerable<T>`, `List<T>`, `T[]` or another collection of `T` | A collection, returned whole. |
| `IQueryable<T>` | A collection the framework counts, sorts and pages in the provider. |
| `ISubject<T>` | A live single model. |
| `ISubject<IEnumerable<T>>` | A live collection. |
| `IAsyncEnumerable<T>` | An asynchronous stream. No frontend proxy is generated for it. |
| `Task<...>` around any of the above | Awaited first, then treated as the inner shape. |

Not discovered: a `Task` without a value, `ValueTask<T>`, a bare `IObservable<T>`, an unrelated scalar or model, and a custom envelope such as `QueryResult` or a hand-built page type. A query that returns another shape belongs on the type it returns: a summary query lives on the summary read model.

With MongoDB, materialize a fluent `Find(...)` with `ToListAsync()` before returning a collection, or return `collection.AsQueryable()` when the client pages. Let storage failures throw; never turn them into `null` or an empty list.

## Arguments and injected services

Arc classifies each parameter by its type:

| Parameter type | Bound from |
| --- | --- |
| Primitive, `Guid`, date/time, enum, `ConceptAs<T>` (nullable or not) | The caller, by name |
| Collection of those (`IEnumerable<int>`, arrays, lists) | The caller; a repeated GET key or a JSON array |
| String-keyed dictionary of those | The caller |
| Any other type the container can supply | Dependency injection |
| `CancellationToken` | The request's abort token; neither argument nor service |

- GET reads arguments from the query string, never from route values. QUERY reads them from `arguments` in the body.
- Optional: a parameter with a default value, a `Nullable<T>` value type, a concept annotated `T?`, and every reference type that is not a concept (such as `string` or a collection) whatever its nullable annotation. These receive their default or null when absent. Required: a non-nullable value type or concept without a default; when it is absent the query answers 400 with a validation error naming the argument, and the method does not run. Over HTTP an empty value (`?name=` on GET, `""` in QUERY `arguments`) is dropped and counts as omitted. To require text or a format on a string, add validation: DataAnnotations on the parameter (`[Required]`, `[RegularExpression]`), a `QueryValidator` over the query's argument model (see Query filters below), or a concept with a `ConceptValidator`.
- A supplied value that cannot convert answers 400 with a validation error naming the argument; the method does not run.
- DataAnnotations on a query parameter are enforced through metadata that Arc's source generator emits; the generator ships with the Arc package, so declare the query in a project that references it. In an assembly built without the generator they are not enforced. They check the bound value only and do not descend into the properties of an object; use a `QueryValidator` for whole-argument and cross-field rules. `[Display]` sets the argument's name in the message. `[Required]` rejects a null or omitted value, except that a non-nullable value parameter with a declared default (`[Required] int size = 10`) may be omitted: it takes its default and is not validated. The other attributes follow DataAnnotations null semantics, so an omitted nullable argument passes `[Range]`.
- Each validation entry carries `message`, `members` and `severity`. `members` holds camelCase paths such as `maximumBalance` or `items[0].name`; a failing concept is reported on the argument or member that holds it, never on `.value`.
- There is no nested-object binding. Flatten a search-criteria object into scalar parameters.
- `page`, `pageSize`, `sortBy`, `sortDirection` and the two first-result wait flags are reserved on GET (case-insensitive). Never give a caller argument one of these names: over GET it never binds, so a required parameter fails as a missing argument (400) and an optional one silently gets its default or null. Give business inputs a distinct name, and read real paging and sorting controls through `IQueryContextManager.Current`; `cratis-arc-page-query` (where installed) covers paging.
- For `string[] zones`, use `?zones=north&zones=south`; GET splits delimited values. Use QUERY `{"arguments":{"zones":["North, Annex"]}}` for a literal comma. For `Dictionary<string,int> limits` send `{"arguments":{"limits":{"north":3}}}`, not `?north=3`.
- Value types, concepts and recognized argument collections remain caller arguments even if the container can resolve them. For other reference types a service registration can change binding to injection.
- Filtering by a caller-supplied owner is not authorization. Check access separately. For the caller's own data mark a parameter `[CallerIdentity(CallerIdentityPart.Id)]` (`string` or `IdentityId`; `CallerIdentityPart.UserName` takes `string` or `IdentityUserName`): Arc fills it from the authenticated identity, never the request, leaves it out of the proxy and refuses an unauthenticated caller. MVC controller actions reject it.
