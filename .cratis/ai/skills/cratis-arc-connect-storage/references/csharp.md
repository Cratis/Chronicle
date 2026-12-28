<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/csharp.md -->
# Connect an Arc C# reader to storage

Names in the examples are illustrative. Use the database the **writer** uses. For a table see [EF Core](csharp-ef.md); for projected edges see [Neo4j](csharp-neo4j.md). For dynamic placement or credentials see [Connection resolution](csharp-connection-resolution.md).

## Bind the document collection

Reference `Cratis.Arc.MongoDB` in the backend. During normal Arc host registration:

```csharp
using Cratis.Arc;
using Microsoft.AspNetCore.Builder;

var builder = WebApplication.CreateBuilder(args);
builder.AddCratisArc(configureBuilder: arc => arc.WithMongoDB());
var app = builder.Build();
app.UseCratisArc();
app.Run();
```

In a host without the Arc builder, `services.AddCratisMongoDB()` or `hostBuilder.AddCratisMongoDB()` takes the same `configureOptions` and `configureMongoDB` callbacks. Set `Cratis:MongoDB:Server` (e.g. `mongodb://localhost:27017`) and `Database` (e.g. `dispatch`); both are required. In the admitted tenant scope inject `IMongoCollection<Shipment> shipments` into the query. The default database resolver selects `dispatch` for the default tenant and `dispatch+A` for tenant A. A new empty database looks exactly like an empty result: test the same known ID with different values in two admitted scopes. The unset tenant and the named `Default` tenant (`TenantId.IsDefault`) both select the bare base database; include both, plus two named tenants, when checking where data lands. Never derive a tenant from a query parameter.

Default naming pluralizes the model name (`Shipments`) and preserves member case. If the writer uses camel case, pass `configureMongoDB: m => m.WithCamelCaseNamingPolicy()` to `WithMongoDB`; pass `pluralizeReadModels: false` only for singular collections. `WithNamingPolicy(policy)` supplies a custom policy. On an injected `IMongoDatabase`, the `Cratis.Arc.MongoDB` extension `database.GetCollection<Shipment>()` (optional `MongoCollectionSettings`) names the collection by the configured policy; for a single legacy name use the driver's `database.GetCollection<Shipment>("outbound")` on the correctly resolved database. Policy changes do not move documents. The policy applies to the whole process: when several hosts run in one process, such as parallel specs, configure the same policy on all of them, because each host replaces the previous one's, with the default if it sets none.

## Select, page and observe

Import `MongoDB.Driver`. In these query fragments `allowed` is a trusted `FilterDefinition<Shipment>` derived from authorization, not supplied by the client:

```csharp
var filter = allowed & Builders<Shipment>.Filter.Eq(s => s.Depot, depot);
var total = await shipments.CountDocumentsAsync(filter);
var page = await shipments.Find(filter).SortBy(s => s.Id).Skip(offset).Limit(size).ToListAsync();
var one = await shipments.Find(filter & Builders<Shipment>.Filter.Eq(s => s.Id, id)).FirstOrDefaultAsync();
var matches = await shipments.Aggregate().Match(filter).ToListAsync();
```

Validate the offset, bound size and allowlist sort members before composing the query. Use `FindByIdAsync(id)` only where ID and tenant are sufficient authorization.

Default to the native driver, not LINQ:

- Build filters, sorts, projections and updates with `Builders<T>`; read with `Find`, or `Aggregate` for anything beyond filter, sort and projection. Compose with `FilterDefinition<T>` and `PipelineDefinition<TInput, TOutput>`.
- A member selector inside a `Builders<T>` call (`Filter.Eq(s => s.Depot, depot)`) only names a field and is fine. `Select`, `GroupBy`, `Join`, casts and method calls on members belong in an aggregation stage. A LINQ expression the driver cannot translate compiles and then fails when the query runs; concept-typed members and casts are the usual cause.
- To skip expression translation, address a field by its stored element name: `Builders<Shipment>.Filter.Eq(new StringFieldDefinition<Shipment, ShipmentId>("_id"), id)`. Stage documents use stored element names too: `shipments.Aggregate().Match(filter).Group(new BsonDocument { { "_id", "$Depot" }, { "count", new BsonDocument("$sum", 1) } })`.
- Filter in the database (`Find` filter or `Match` stage), never after `ToList()`.
- The one use of `shipments.AsQueryable()` is a finite query whose window Arc applies from the request (`cratis-arc-page-query`). In that case, and with `Observe`, do not also write `Skip`, `Limit` or a client-chosen sort; a materialized `Find(...).ToListAsync()` result is not paged by Arc, so keep it for bounded sets or page it yourself as above.

```csharp
var live = shipments.Observe(filter);
var first = shipments.ObserveSingle(filter);
var byId = shipments.ObserveById(id);
var summary = watcher.Observe<Shipment>(s => s.Depot == depot).Join<Depot>(d => d.Code == depot)
    .Select((loads, depots) => new { Loads = loads.Count(), Depots = depots.Count() });
```

Use a replica set or sharded deployment for change streams. `Observe` accepts a predicate or driver filter and optional nongeneric `FindOptions` (e.g. `MaxTime`). It emits the initial query result then updates; keep and dispose the subscription. Lists apply query-context sorting, paging and totals; pass `ignoreQueryContext: true` for auxiliary lists. Singles ignore paging and emit null when missing. Inject `IMongoDBWatcher` for a shared database stream (`GetChanges(database)`) or the join above; optionally chain a second `Join` before `Select`. Bound all joined inputs; `Select` combines snapshots, not a database-side join.

For command read-model injection, mark the class `[ReadModel]` and map its BSON ID. MongoDB is a fallback when no owning provider claims the type. A missing command key fails validation; a valid key without a document yields null for a nullable dependency.

For application-owned documents only: `await shipments.InsertOneAsync(item)`, `ReplaceOneAsync(filter, item)`, `UpdateOneAsync(filter, Builders<Shipment>.Update.Set(s => s.Depot, depot))` and `DeleteOneAsync(filter)` use native driver semantics. Constrain a single-item mutation by the admitted identity. Create indexes via `shipments.Indexes.CreateOneAsync(new CreateIndexModel<Shipment>(Builders<Shipment>.IndexKeys.Ascending(s => s.Depot)))` during provisioning, not query execution.

## Placement, ownership and mapping exceptions

- To place tenants on other servers or databases, or give them their own credentials, use [connection resolution](csharp-connection-resolution.md). `m.WithDatabaseResolver<DepotDatabase>()` with an `IMongoDatabaseNameResolver` only renames the database, for example to match existing names; it never changes the server or credentials. It must keep the default-tenant mapping: when `TenantId.IsDefault` (unset or the named `Default` tenant) return the bare base name. Suffixing the default tenant reads a database nothing writes to, and MongoDB returns empty results without an error. Prefer the registered scoped collection over creating clients. If a separate configured client really is needed, `IMongoDBClientFactory.Create()` also has settings, URL and connection-string overloads; it does not select the collection for you.
- For a named sink configure `Cratis:MongoDB:Sinks:reporting:Server` or `ServerFile` (secret file). Use Chronicle's `[Sink("reporting")]` or Arc's `[ReadModelSink("reporting")]` from `Cratis.Arc.Sinks` (Arc wins). Inject the model's collection normally. Lower-level code uses `IMongoDBReadModelDatabases.GetFor(typeof(Shipment))` or `IMongoDBSinks.GetClientFor("reporting")`. Unknown named sinks fail rather than falling back.
- Leave `DirectConnection` unset to preserve the URI setting; true pins a server, not a change-stream capability. `EnableResilience` defaults on: async collection-not-found may return empty/default or wait on a stream. Set false for native driver failure behavior. `LogCommandBodies` is off; enable only in a controlled environment without sensitive data.
- Concepts serialize as their underlying values; use nested mapped types for actual subdocuments. Arc supplies serializers for temporal and geospatial values and polymorphic discrimination. Match stored IDs and discriminators, not just the apparent JSON shape.
- Arc's default serializer stores a `DateTimeOffset` as a BSON date holding its `ToUnixTimeMilliseconds()` value. The offset and sub-millisecond ticks are lost, and the value reads back as `+00:00`. When local time matters, store the offset or time-zone ID in its own field. For equality with a stored value, compare the `ToUnixTimeMilliseconds()` results of both values rather than trimming ticks yourself; use a stable key if distinct instants can share a millisecond. That serializer accepts only `BsonType.DateTime` (default) and `BsonType.String`; `Int64` throws. `String` is not a lossless alternative: its format does not round-trip. For a different storage contract, set an application-owned serializer on that member in a class map (`SetSerializer`).
- Configure maps **before first use** (driver maps freeze). For example:

```csharp
public class ShipmentMap : IBsonClassMapFor<Shipment>
{
    public void Configure(BsonClassMap<Shipment> map)
    {
        map.AutoMap();
        map.SetIdMember(map.GetMemberMap(s => s.Id));
        map.GetMemberMap(s => s.Depot).SetElementName("hub");
    }
}
```

Maps, pack providers and filters are discovered. For explicit builder registration use `m.AddClassMap<ShipmentMap>()` or `m.AddConventionPackFilter<ShipmentFilter>()` when not already discovered. Implement `ICanProvideMongoDBConventionPacks.Provide()` returning e.g. `[new("Depot enums", new ConventionPack { new EnumRepresentationConvention(BsonType.String) })]`; constrain its scope with `ICanFilterMongoDBConventionPacksForType.ShouldInclude(name, pack, type)` (e.g. `name != "Depot enums" || type == typeof(Shipment)`). `[IgnoreConventions]` opts out of Arc packs; supply the complete mapping instead.

## Not supported in this SDK

- No Arc MongoDB `PoolSize` option: size native driver pools through the connection string, accounting for distinct destinations and identities.
- No Arc document-renderer row-filter/release hooks: compose the admitted filter before reads, counts and pages. For Chronicle-controlled encrypted data use the owning service's authorized release path, not a direct BSON read.
- No renderer byte budget or configurable watcher quotas for databases, subscribers and queues. Bound selection, duration, page size and subscription admission in the application; reject unbounded live joins.

## Common mistakes

- Choosing the database from a caller argument instead of the admitted tenant.
- Changing the naming policy without checking the writer’s existing collection and field names.
