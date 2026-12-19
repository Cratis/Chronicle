<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/typescript-drizzle.md -->
# Bind a relational read model with Drizzle

Install `@cratis/arc.drizzle`, `drizzle-orm` and the driver for the existing database. Create the native Drizzle database with that driver. Importing the integration installs the builder extension; alternatively call `withDrizzle(builder, options)`. A binding does not create tables.

```ts
import { pgTable, text } from 'drizzle-orm/pg-core';
import { DrizzleDialect, drizzleReadModel, type DrizzleReadModels } from '@cratis/arc.drizzle';

const parcels = pgTable('parcels', {
    id: text('parcel_id').primaryKey(), depot: text('depot').notNull()
});
@readModel()
class DepotParcels {
    @query(service(drizzleReadModel(Parcel)), queryOptions())
    static page(rows: DrizzleReadModels<Parcel>, options: QueryOptions) {
        return rows.queryPage(undefined, options);
    }
}
builder.add(DepotParcels).withDrizzle({ dialect: DrizzleDialect.PostgreSQL,
    databaseFactory: tenant => directory.drizzleDatabase(tenant), readModels: [{ type: Parcel, table: parcels }] });
```

Here `Parcel` and the Arc decorators are as in the document example. Map each `@field` to a matching table property; physical column names may differ. A primary key is required for stable paging. Explicitly register each pair once; there is no model discovery. Select `DrizzleDialect.MySQL` or `.SQLite` for those providers. Set exactly one of `databaseFactory` (lowercase trusted tenant and execution context; may be async) or `database` (default tenant only). Never fall back across tenants.

- **Column conversion:** e.g. `id: pgColumn(guidCodec(DrizzleDialect.PostgreSQL))('parcel_id').primaryKey()` for a Guid model key. Use `mysqlColumn` or `sqliteColumn` for those dialects. `conceptCodec(DepotCode, ConceptCodecKind.String, dialect)` wraps a concept with matching static `valueType`; Number and Guid kinds are also supported, with optional varchar length for MySQL string concepts. `dateOnlyCodec`, `timeOnlyCodec`, `timeSpanCodec` are codec values, not factories. `jsonCodec(dialect, validateManifest)` validates structured data. Implement `ColumnCodec` (`sqlType`, `toDriver`, `fromDriver`) for a different representation.
- **Reads:** `rows.find(eq(parcels.depot, depot), options.sorting)` uses a Drizzle predicate (`eq` from `drizzle-orm`); `rows.findOne(predicate)` returns `undefined` on miss, `rows.findById(keyString)` returns `null` and requires a single primary key. `queryPage(predicate, options)` counts and pages in SQL. List and unpaged results exceeding `maxPageSize` fail; default 100, configurable 1–10000. Registered models also support `@inject(commandReadModel(Parcel))` by single key.
- **Writes:** `drizzleReadModel(Parcel)` is read-only. Inject `drizzleDatabase<typeof db>()` for a tenant-bound handle; for application-owned records only, `await handle.native.insert(parcels).values({ id, depot })`. No tracked context, save-changes or Arc upsert: use native dialect-specific writes and database credentials with the required privileges only.
- **In-process observation:** opt in with `observation: DrizzleObservation.InProcess`. After a successful application write, `handle.notifyChanged(parcels)` (or pass the registered model); for an outer transaction announce only after commit. Return `rows.observe(predicate)`, `rows.observeById(keyString)` or `rows.observePage(predicate, options)` from the observable query. No observation is configured by default; local announcements cannot detect another writer.
- **Cross-process PostgreSQL:** install `pg`; set `observation: { mode: DrizzleObservation.PostgreSQLNotify, listener: tenant => nodePostgresListener(new Client(directory.pgConfig(tenant))) }`. Allocate a dedicated listener, not a borrowed pool client. Install the SQL returned by `postgresqlChangeTrigger(parcels, { schema: 'dispatch' })` in the writer's matching schema through a migration. Register physical base tables, not aliases. Notifications refresh committed snapshots, not every intermediate state. Reconnect refreshes snapshots; exhausted retries terminate observation. `notifyChanged` does not publish locally in this mode.

Not supported in this SDK: EF/JPA context registration or read-only context enforcement (use explicit Drizzle bindings and restricted database roles); cross-process SQL notifications for MySQL/SQLite (refresh explicitly or coordinate with the writer).
