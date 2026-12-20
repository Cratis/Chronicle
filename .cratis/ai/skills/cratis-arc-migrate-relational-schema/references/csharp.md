<!-- cratis-ai-managed: skills/cratis-arc-migrate-relational-schema/references/csharp.md -->
# Migrate a relational schema in C#

## Contents

- Prerequisites
- Add a column to an existing table
- Create a table
- Column helpers
- Provider-specific SQL
- JSON columns
- Schema-purpose connections
- Change notifications
- Not supported in this SDK
- Common mistakes

## Prerequisites

Reference `Cratis.Arc.EntityFrameworkCore`, the EF Core design package and the `dotnet-ef` tool in the project that owns the context. Migrations are ordinary EF Core migrations; Arc adds provider-aware column helpers and JSON-aware SQL generation. Names below are illustrative.

For portable columns use the matching Arc column helper rather than hard-coding a provider type in `AddColumn<T>`. For a `[Json]` property use `AddJsonColumn<T>` on an existing table or `JsonColumn<T>` when creating one.

Design-time context creation must supply the same entity maps, concept conversions and GUID storage options as runtime registration. A context constructed directly, without the application's service provider, does not discover maps, so a migration generated from it does not represent the runtime model. Confirm with `dotnet ef dbcontext info` that the intended context and provider are selected.

Use `dotnet ef migrations remove`, or edit a migration, only while it has never been applied to a shared database or pushed; otherwise add a corrective migration. `Database.EnsureCreated()` and `EnsureCreatedAsync()` build the schema from the current model without migration history: they never upgrade an existing database and do not test a migration, so never rehearse with them or mix them with a migration-managed database. Rehearse with `dotnet ef database update` or `Database.MigrateAsync()`.

## Add a column to an existing table

Add the nullable property to the entity and its mapping, then run `dotnet ef migrations add AddDispatchNote`. Review the snapshot and both methods, and replace a provider-specific `AddColumn` with the helper when the migration must run on more than one provider:

```csharp
using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

public partial class AddDispatchNote : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddStringColumn("DispatchNote", "Deliveries", maxLength: 500);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("DispatchNote", "Deliveries");
}
```

The column is nullable and no row is backfilled. For a table in a named schema add `schema: "logistics"`.

Check on a disposable database at the previous migration: `dotnet ef migrations script <Previous> AddDispatchNote` shows the SQL; `dotnet ef database update AddDispatchNote` applies it; `dotnet ef migrations list` must show it applied. From a fresh context read an existing delivery with a null note, then write a note and read it back. If the scaffold proposes unrelated changes, fix design-time context creation rather than editing them out. Roll back with `dotnet ef database update <Previous>`, where `<Previous>` is the exact migration deployed before this one; `dotnet ef migrations list` must then show it as the last applied.

## Create a table

The table-creation helpers extend the columns builder and take the migration builder as first argument:

```csharp
migrationBuilder.CreateTable(
    name: "Depots",
    columns: table => new
    {
        Id = table.AutoIncrementColumn(migrationBuilder),
        Name = table.StringColumn(migrationBuilder, maxLength: 100, nullable: false),
        IsOpen = table.BoolColumn(migrationBuilder, nullable: false)
    },
    constraints: table => table.PrimaryKey("PK_Depots", depot => depot.Id));
```

## Column helpers

Add-column helpers extend `MigrationBuilder` and take `name`, `table` and optional `schema`. Every helper returns the EF operation builder, so further annotations can be chained. The type comes from `migrationBuilder.ActiveProvider`; any provider other than PostgreSQL, SQL Server or SQLite throws `UnsupportedDatabaseType`.

| Create table | Add column | Options | PostgreSQL | SQL Server | SQLite |
| --- | --- | --- | --- | --- | --- |
| `StringColumn` | `AddStringColumn` | `maxLength`, `nullable`, `defaultValue` | `VARCHAR(n)` / `TEXT` | `NVARCHAR(n)` / `NVARCHAR(MAX)` | `TEXT` |
| `NumberColumn<T>` | `AddNumberColumn<T>` | `nullable`, `defaultValue` | by `T` | by `T` | by `T` |
| `BoolColumn` | `AddBoolColumn` | `nullable`, `defaultValue` (false) | `BOOLEAN` | `BIT` | `INTEGER` |
| `AutoIncrementColumn` | `AddAutoIncrementColumn` | none; non-null, no primary key | `INTEGER`, identity by default | `BIGINT`, identity | `INTEGER`, autoincrement annotation |
| `GuidColumn` | `AddGuidColumn` | `nullable` | `UUID` | `UNIQUEIDENTIFIER` | `BLOB` |
| `DateTimeOffsetColumn` | `AddDateTimeOffsetColumn` | `nullable` | `TIMESTAMPTZ` | `DATETIMEOFFSET` | `TEXT` |
| `JsonColumn<T>` | `AddJsonColumn<T>` | none; non-null | `jsonb` | `nvarchar(max)` | `text` |
| — | `AddPointColumn` | `nullable` | `geometry(Point, 4326)` | `geography` | `TEXT` |
| — | `AddLineStringColumn` | `nullable` | `geometry(LineString, 4326)` | `geography` | `TEXT` |
| — | `AddPolygonColumn` | `nullable` | `geometry(Polygon, 4326)` | `geography` | `TEXT` |

`nullable` is true wherever it is an option.

Number types (`T` is any `INumber<T>`):

| `T` | PostgreSQL | SQL Server | SQLite |
| --- | --- | --- | --- |
| `byte` | `SMALLINT` | `TINYINT` | `INTEGER` |
| `char`, `sbyte`, `short` | `SMALLINT` | `SMALLINT` | `INTEGER` |
| `ushort`, `int` | `INTEGER` | `INT` | `INTEGER` |
| `uint`, `long` | `BIGINT` | `BIGINT` | `INTEGER` |
| `ulong` | `NUMERIC(20,0)` | `DECIMAL(20,0)` | `INTEGER` |
| `float` | `REAL` | `REAL` | `REAL` |
| `double` | `DOUBLE PRECISION` | `FLOAT` | `REAL` |
| `decimal` | `DECIMAL` | `DECIMAL(18,2)` | `REAL` |
| any other, such as `Int128` or `Half` | `INTEGER` | `INT` | `INTEGER` |

- A `decimal` needing other precision, exact decimals on SQLite, or a numeric type outside the table needs EF's own `AddColumn` with an explicit type.
- `AddBoolColumn` on a populated table writes the default (false) into existing rows even when the column is nullable.
- The auto-increment helpers set only the type and the provider's value-generation annotation; neither declares a primary key. The column is declared with an `int` CLR type but is `BIGINT` on SQL Server; make the model property's type match the column you deploy, and read a row back.
- On SQLite, autoincrement is valid only on an `INTEGER PRIMARY KEY`: make an `AutoIncrementColumn` the table's single-column primary key, as in Create a table. SQLite cannot add a primary-key column to an existing table, so `AddAutoIncrementColumn` cannot give an existing SQLite table generated values. Rebuild that table in a reviewed migration instead: create the new table, copy the rows, drop the old table and rename the new one.
- On SQLite, `BaseDbContext` stores `Guid` values and Guid-backed concepts as text (`D` format), while `GuidColumn` declares `BLOB`. SQLite accepts the text; rows written as binary by other code will not match. Check existing rows before reusing a column, and change the representation only as a new column. On PostgreSQL and SQL Server the model uses the provider's native mapping.
- A `ConceptAs<T>` property is stored as its underlying `T`, so declare its column with the helper for `T`.
- Geometry helpers take the `Cratis.Geospatial` shapes and only declare the column; they install no spatial provider mapping or converter. A property configured with `AsPoint()`, `AsLineString()` or `AsPolygon()` is stored as a plain JSON string, so give it a string column (`AddStringColumn`), not a geometry column. Use a geometry helper only together with a native spatial mapping the application configures itself.

## Provider-specific SQL

When one migration must emit different SQL per provider, branch on `migrationBuilder.GetDatabaseType()` (namespace `Cratis.Arc.EntityFrameworkCore`). It returns `DatabaseType.PostgreSql`, `DatabaseType.SqlServer` or `DatabaseType.Sqlite` and throws `UnsupportedDatabaseType` for any other provider. Outside a migration, `dbContext.Database.GetDatabaseType()` answers the same for a running context.

```csharp
if (migrationBuilder.GetDatabaseType() == DatabaseType.PostgreSql)
{
    migrationBuilder.Sql("""CREATE INDEX "IX_Deliveries_Reference" ON "Deliveries" (lower("Reference"));""");
}
else
{
    migrationBuilder.CreateIndex("IX_Deliveries_Reference", "Deliveries", "Reference");
}
```

Rehearse every branch on its provider, and give `Down` the same branches.

## JSON columns

Import `Cratis.Arc.EntityFrameworkCore.Json`. Mark the entity property (or record constructor parameter) `[Json]`; `BaseDbContext` (or `ApplyJsonConversion` in your own `OnModelCreating`) then maps it to `jsonb`, `nvarchar(max)` or `TEXT` with a JSON value converter and comparer. A scaffolded migration declares that column without Arc's JSON marker, so replace it with `table.JsonColumn<RoutePlan>(migrationBuilder)` or `migrationBuilder.AddJsonColumn<RoutePlan>("Plan", "Deliveries")`. The helper column is always non-null; make the property non-nullable to match.

Two restrictions apply. `[Json]` works only on reference types (a class, record or collection); a value type such as a struct or record struct fails when the model is built. The SQL Server check uses one-argument `ISJSON`, which accepts only a JSON object or array, so a property that serializes to a bare string, number or boolean (a `[Json]` string, for example) is rejected whenever a value is written. For a column validated on every provider, store an object or array.

On a populated table, stage it: add the column nullable with EF's own `AddColumn` and the provider's JSON type, and keep the validation by chaining the marker; backfill; then make it non-null with `AlterColumn` in a later migration.

```csharp
migrationBuilder.AddColumn<string>("Plan", "Deliveries", type: "jsonb", nullable: true)
    .Annotation(JsonColumnMigrationExtensions.CratisColumnTypeAnnotation, JsonColumnMigrationExtensions.JsonColumnType);
```

The PostgreSQL check allows `NULL` explicitly and the SQL Server `ISJSON` check passes for `NULL`, so they hold while the column is staged. On SQLite the check is `json_valid`; test that the staged column accepts `NULL` before relying on it. Inspect the SQL of both steps on every target provider, including whether the check survives the non-null step.

The JSON check and index are emitted by Arc's SQL generators (`MigrationsSqlGeneratorForPostgreSQL`, `MigrationsSqlGeneratorForSqlServer`, `MigrationsSqlGeneratorForSqlite`). Arc's connection-string registration (`WithEntityFrameworkCore`, `UseDatabaseFromConnectionString`) installs the matching one; with a hand-configured provider call `ReplaceService<IMigrationsSqlGenerator, …>()` on the options, including in the design-time factory. Expected SQL for an added column:

- SQLite: `CHECK (json_valid(...))` in the column definition (also when creating a table).
- SQL Server: a separate `CK_<table>_<column>_IsJson` constraint using `ISJSON`.
- PostgreSQL: a `CK_<table>_<column>_IsJson` constraint and an `IX_<table>_<column>_Jsonb` GIN index with `jsonb_path_ops`, as separate commands; names over 63 bytes are shortened with a stable hash suffix.

If the script lacks them, the generator is not registered for the context the tool created.

## Schema-purpose connections

When Arc connection resolution supplies credentials, runtime operations resolve for the runtime purpose. Wrap only the migration so the resolver is asked for schema credentials:

```csharp
using (ConnectionPurposeScope.Begin(ConnectionPurpose.Schema))
{
    await dbContext.Database.MigrateAsync();
}
```

Both types are in `Cratis.Arc.Connections`. Run this from a deployment step, not on a request. Test both identities and never grant schema rights to the runtime identity.

With a database per tenant, select each tenant with `ITenantScope` (`Cratis.Arc.Tenancy`) and create the context in a DI scope inside it, so the connection resolves for that tenant:

```csharp
foreach (var tenant in tenants)
{
    using (tenantScope.Begin(tenant))
    using (ConnectionPurposeScope.Begin(ConnectionPurpose.Schema))
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DispatchDbContext>();
        await dbContext.Database.MigrateAsync();
    }
}
```

`tenants` is the application's own list. `ITenantScope` works only while Arc's own tenant accessor is the registered `ITenantIdAccessor`. A tenant scope selects a database; it does not authorize access to it. Let the first failure stop the loop, then check `__EFMigrationsHistory` in each database.

## Change notifications

An observed query on PostgreSQL listens on a channel per table and, when its connection opens, tries to create the trigger that notifies it. Without the right it logs a warning and keeps listening, so changes from other processes are missed. When the runtime identity cannot change the schema, install the trigger in a migration with `migrationBuilder.Sql(...)`, using the names Arc listens for. For table `Deliveries` in schema `logistics` (identifiers in function, trigger and channel names are lower-cased; without a schema, leave out the `logistics_` part and the schema qualifier):

```sql
CREATE OR REPLACE FUNCTION notify_logistics_deliveries_changes()
RETURNS TRIGGER AS $$
BEGIN
    PERFORM pg_notify('table_change_logistics_deliveries', TG_OP);
    RETURN COALESCE(NEW, OLD);
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trigger_logistics_deliveries_notify ON "logistics"."Deliveries";
CREATE TRIGGER trigger_logistics_deliveries_notify
AFTER INSERT OR UPDATE OR DELETE ON "logistics"."Deliveries"
FOR EACH ROW EXECUTE FUNCTION notify_logistics_deliveries_changes();
```

Renaming an observed table in place (`RenameTable`) keeps its trigger, which goes on notifying the old table's channel, while Arc listens on the new name's channel and installs a second trigger only if the runtime identity may. In the rename migration, drop the old pair and install the pair for the new name. For `Deliveries` renamed to `Shipments`:

```sql
DROP TRIGGER IF EXISTS trigger_logistics_deliveries_notify ON "logistics"."Shipments";
DROP FUNCTION IF EXISTS notify_logistics_deliveries_changes();
```

followed by the SQL above with `shipments` in the function, trigger and channel names and `"logistics"."Shipments"` as the table. A replacement table needs only the new pair.

On SQL Server, observation uses `SqlDependency`, which needs Service Broker. If it is disabled, Arc runs `ALTER DATABASE [<database>] SET ENABLE_BROKER WITH ROLLBACK IMMEDIATE`, which can end other sessions and roll back their transactions. Enable Service Broker in a deployment step during a maintenance window instead, outside a migration transaction (`migrationBuilder.Sql(sql, suppressTransaction: true)` if it must be a migration), and give the runtime identity the query-notification permissions `SqlDependency` needs.

SQLite has no cross-process notification: observed queries see only changes saved through the same process, and there is nothing to install.

## Not supported in this SDK

- Create-table forms for point, line string and polygon — add the column with the add-column helper in the same migration.
- Adding an auto-increment column to an existing SQLite table — rebuild the table in a reviewed migration.
- Nullable or defaulted JSON columns through the helpers — stage the change as described under JSON columns.
- Providers other than PostgreSQL, SQL Server and SQLite — use EF's own column operations with explicit types.

## Common mistakes

- Rehearsing with `EnsureCreated()` instead of applying the migration.
- Editing a shared, applied migration rather than adding a corrective one.
