<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/typescript.md -->
# Connect a Node server to the writer's store

Use `@cratis/arc.mongodb` with the `mongodb` driver for documents. For an existing SQL table use [Drizzle bindings](typescript-drizzle.md) instead. Names are illustrative.

## Register the document binding

```ts
import { field } from '@cratis/fundamentals';
import { key, query, queryOptions, readModel, service, type QueryOptions } from '@cratis/arc.core';
import { mongoCollection, type MongoCollection } from '@cratis/arc.mongodb';

class Parcel {
    @field(String) @key() id!: string;
    @field(String) depot!: string;
}
@readModel()
class DepotParcels {
    @query(service(mongoCollection(Parcel)), queryOptions())
    static page(parcels: MongoCollection<Parcel>, options: QueryOptions) {
        return parcels.queryPage({}, options);
    }
}
builder.add(DepotParcels).withMongoDB({ server: mongoUri, database: 'dispatch', readModels: [Parcel] });
```

Supply `mongoUri` from deployment configuration. Explicit options override `Cratis.MongoDB` configuration; `withMongoDB(builder, options)` is the function form. Register every injectable model in `readModels`. Registration also installs command lookup (`@inject(commandReadModel(Parcel))` resolves the command key in the current scope) and shares the registered collection name with cooperating integrations.

- Choose exactly one of `server`, `serverResolver`, or `client`. Arc caches URI-created clients by URI and closes them on disposal. For driver-specific topology or pool settings pass an application-owned `client: new MongoClient(uri, { maxPoolSize: 20 })` and close it yourself. Resolve `mongoClientFactory` and call `.get(context)` only when a driver client is needed.
- The scope must have a tenant. `default` reads `dispatch`; other tenants read `dispatch+<lowercase tenant>`. For different placement use `databaseNameResolver: tenant => directory.database(tenant)` instead of `database`, and, if needed, `serverResolver: tenant => directory.uri(tenant)` instead of `server`. Both receive the trusted lowercase tenant and execution context; reject missing placement.
- `defaultMongoNamingPolicy` preserves property names and pluralizes the class name (`Parcels`). Select `namingPolicy: camelCaseMongoNamingPolicy` for camel case, or provide `{ propertyName, collectionName }` functions. `collectionName: type => physicalNames.get(type)!` overrides just collection selection; validate that every registration has a mapping. None of these rename data.
- `MongoDocumentCodec` uses `@field` metadata and one `@key()` or conventional `id`. The key becomes `_id`, GUIDs use standard UUID binary, concepts use their underlying value, decorated nested models and registered derived types round-trip (discriminator `_derivedTypeId`). Use `parcels.codec.fieldName('depot')` and `.id(key)` to build physical filters. For Point, LineString and Polygon use `encodeGeometry(shape)` / `decodeGeometry(Point, bson)` for GeoJSON. Only set `ignoreConventions: true` for already driver-shaped documents: serialization copies fields, without mapping the key or converting values.

## Read, write and observe

Use `parcels.find({ depot }, { limit: 10 })` for a bounded list, `parcels.findById(key)` for a model or `null`, or `parcels.native.findOne({ depot })` for a raw document. Typed reads retry recognized transient failures, not missing matches. `queryPage` counts and pages in storage; sort names must resolve to model fields, `_id` breaks ties, pages start at zero. `maxPageSize` defaults to 100; oversized pages or oversized unpaged results fail. Plain `find()` is not page-limited.

Use `native.aggregate(pipeline)` for a driver pipeline. Only on an application-owned write path, `await parcels.native.insertOne(parcels.codec.serialize(parcel))`; likewise use `replaceOne`, `updateOne`, `deleteOne` with physical keys and fields. `await parcels.native.createIndex({ depot: 1 })` indexes the physical field. Do not write into Chronicle output.

In an observable query return `parcels.observe({ depot })` or `parcels.observeById(key)` for an initial snapshot and refreshed results. `await parcels.observeIterable({ depot })` and `await parcels.observeByIdIterable(key)` open async iterators; close the observation when done. `maxObservableItems` (default 1000) bounds each full snapshot; overflow fails rather than truncating. Change streams require a replica set or sharded cluster, not a standalone server.

Resolve `mongoDBWatcher` and all participating collections in the same scope. For changes on either side use `watcher.observe(parcels, { depot }).join(scans).select((ps, ss) => ({ parcels: ps, scans: ss }))`. Add a second `.join(routes)` for a three-way selector; each join accepts its own filter. `watcher.changes(parcels)` emits raw changes instead of snapshots. Test a write after subscribing, and verify the same key returns independent values in two authorized tenants.

## Raw rows and Chronicle release

Use `MongoReadModels` when the query needs whole driver documents rather than decoded classes. Constrain both tenant and rows on the server:

```ts
const rows = new MongoReadModels<{ _id: string; depot: string }, string>({
    client, databaseForTenant: tenant => directory.database(tenant),
    filterFor: (depot, context) => admittedDepotFilter(context, depot),
    sortableFields: ['depot'], readModel: Parcel
}, 'Parcels');
return rows.queryPage(context, depot, options);
```

Import `MongoReadModels` from `@cratis/arc.mongodb`. `admittedDepotFilter` is application code returning an authorized Mongo filter, never unchecked request JSON. `find(context, depot)` applies it; `findById(context, depot, key)` intersects it with a primitive or ObjectId identity. `page(context, depot, { page: 0, pageSize: 20 })` returns provider data (`items`, `paging`); `queryPage` returns an Arc query page and rejects client sorting outside `sortableFields`. Both count matching rows, stabilize sort by `_id`, and enforce `maxPageSize` (default 100).

Set `readModel` for typed raw documents routed through the Chronicle release integration; marking a document is not itself decryption. Keep the whole document (projections rejected). Subject defaults to `__subject`, then string/finite numeric `_id`; supply `subjectFor: doc => doc._id` only when that is the writer's subject. For plain application documents omit both options.

## Not supported in this SDK

- No Arc named-sink client/database registry, convention packs, BSON class-map registration or per-type convention exclusion. Bind the actual destination explicitly; use a native driver mapping for exceptions.
- No built-in template/HTTP credential resolution, identity cache/invalidation or schema-purpose switch. Resolve placement from trusted configuration and manage credentials, rotation and migration access separately.
- No Arc direct-connection, pool, resilience or command-body logging switches. Configure the native client for topology/pooling; preserve read failures and avoid logging payloads. No byte, duration or watcher fan-out budget options in the typed binding: bound query scope, subscriptions and deployment resources separately.
- No Arc Neo4j placement, scoped session, result mapping or graph-view integration. Query through the owning graph service instead.
