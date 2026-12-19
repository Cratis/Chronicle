<!-- cratis-ai-managed: skills/cratis-arc-migrate-relational-schema/references/typescript.md -->
# Migrate a relational schema in TypeScript

## Contents

- Add a column to an existing table
- Apply before serving
- What Arc checks
- Column types
- Change notifications
- Not supported in this SDK

Arc's SQL integration is `@cratis/arc.drizzle`. It maps read-model fields to Drizzle table columns and never creates tables, adds columns or runs migrations; the host owns the schema and uses drizzle-kit. Names are illustrative.

## Add a column to an existing table

Declare the column in the Drizzle table and the field on the read model, under the same property key:

```typescript
import { pgTable, text } from 'drizzle-orm/pg-core';
import { field, Guid } from '@cratis/fundamentals';
import { key, nullable } from '@cratis/arc.core';
import { DrizzleDialect, guidCodec, pgColumn } from '@cratis/arc.drizzle';

export const deliveries = pgTable('deliveries', {
    id: pgColumn(guidCodec(DrizzleDialect.PostgreSQL))('id').primaryKey(),
    dispatchNote: text('dispatch_note')
});

export class Delivery {
    @field(Guid) @key() id!: Guid;
    @field(String) @nullable() dispatchNote!: string | null;
}
```

Generate the SQL from the same declarations and review it before committing:

```bash
npx drizzle-kit generate --dialect postgresql --schema ./Features/Deliveries/Deliveries.ts --out ./drizzle
```

Expect one nullable `dispatch_note` column on `deliveries`. drizzle-kit cannot know that a new `NOT NULL` column on a populated table needs a default or a backfill, or that a rename is not a drop and an add.

## Apply before serving

Apply from a deployment script the application owns, before the new version starts, once per tenant database:

```typescript
import { drizzle } from 'drizzle-orm/node-postgres';
import { migrate } from 'drizzle-orm/node-postgres/migrator';
import { Pool } from 'pg';

for (const tenant of tenants) {
    const pool = new Pool({ connectionString: migrationConnectionFor(tenant) });
    try {
        await migrate(drizzle(pool), { migrationsFolder: './drizzle' });
    } finally {
        await pool.end();
    }
}
```

`tenants` and `migrationConnectionFor` are the application's own. Applied migrations are recorded in each database, so a rerun applies only new ones. Let the first failure stop the loop. Do not run migrations from the `databaseFactory` passed to `withDrizzle`: it runs on requests, concurrently, under the application's credentials.

## What Arc checks

When `{ type: Delivery, table: deliveries }` is registered in `withDrizzle`, Arc verifies at startup that every `@field` has a column with the same key in the table **declaration** (`Drizzle model Delivery has no column for field: dispatchNote` otherwise). It does not inspect the database: a declared column missing from the database fails when a query runs. Arc selects only declared fields plus primary-key columns, so an extra database column is harmless and enables the ordering in Other changes in the skill.

## Column types

The physical type comes from the Drizzle column. Wrap an Arc codec with `pgColumn`, `mysqlColumn` or `sqliteColumn` wherever a field is not a plain string, number or boolean; drizzle-kit reads the SQL type the codec declares, and `sqliteColumn` turns `date` and `time` into `text`.

| Codec | PostgreSQL | MySQL | SQLite |
| --- | --- | --- | --- |
| `conceptCodec(Type, ConceptCodecKind.String, dialect)` | `text` | `text`, or `varchar(n)` with a fourth length argument | `text` |
| `conceptCodec(Type, ConceptCodecKind.Number, dialect)` | `double precision` | `double` | `real` |
| `conceptCodec(Type, ConceptCodecKind.Guid, dialect)` | `uuid` | `char(36)` | `text` |
| `guidCodec(dialect)` | `uuid` | `char(36)` | `text` |
| `dateOnlyCodec` | `date` | `date` | `text` |
| `timeOnlyCodec` | `time` | `time` | `text` |
| `timeSpanCodec` | `text` | `text` | `text` |
| `jsonCodec(dialect, validate)` | `jsonb` | `json` | `text` |

- A concept passed to `conceptCodec` must declare its primitive, because generic types are erased at runtime: `class CarrierId extends ConceptAs<Guid> { static readonly valueType = Guid; }` (`String`, `Number` or `Guid`). A missing or mismatched marker throws `Concept <name> does not match <kind>` when the codec is created. Number concepts must be finite.
- The fourth `conceptCodec` argument (1 to 65535) is accepted only for a MySQL string concept; use it for an indexed or primary-key column instead of unindexed `text`.
- GUIDs are canonical text on MySQL and SQLite, never binary. A SQLite table created by the C# migration helpers stores GUIDs as `BLOB`; do not reuse it without a data migration.
- With `mysql2`, create the pool with `dateStrings: true` (for example `createPool({ uri, dateStrings: true })`); otherwise MySQL `DATE` values arrive as JavaScript `Date` objects, which `dateOnlyCodec` cannot parse.
- `jsonCodec` runs `validate` on every read; it adds no validity check or index to the database.

For a value no built-in codec covers, implement `ColumnCodec<T, Driver>` (`Driver` is the driver's value type, `string` unless given): `sqlType` is the type drizzle-kit emits, `toDriver` converts on writes and `fromDriver` on reads.

```typescript
import { pgTable } from 'drizzle-orm/pg-core';
import { pgColumn, type ColumnCodec } from '@cratis/arc.drizzle';

// Weight is an illustrative value class holding whole grams.
const weightCodec: ColumnCodec<Weight, number> = {
    sqlType: 'integer',
    toDriver: weight => weight.grams,
    fromDriver: grams => new Weight(grams)
};

export const parcels = pgTable('parcels', { weight: pgColumn(weightCodec)('weight_grams') });
```

A codec fixes both the SQL type and the stored encoding, and drizzle-kit diffs only the type. Switching a `text` column between a plain `text()`, a string concept, `timeSpanCodec` or (on SQLite) `guidCodec` or `jsonCodec` generates no SQL but can change what is stored and what decodes. Compare the type and the encoding independently; if either changes, or existing values do not decode under the new codec, follow Rename or change a representation in the skill.

## Change notifications

Arc never installs database objects. Cross-process observation on PostgreSQL (`observation: { mode: DrizzleObservation.PostgreSQLNotify, listener }` in `withDrizzle`) needs a trigger on every observed table, installed by a migration. Create an empty custom migration (`drizzle-kit generate --custom --name observe_deliveries`, with the same dialect, schema and output options as above) and paste in the SQL returned by:

```typescript
import { postgresqlChangeTrigger } from '@cratis/arc.drizzle';

const migrationSql = postgresqlChangeTrigger(deliveries, { schema: 'public' });
```

- Pass `schema` for a schema-less table, even when it is `public`; omit it for a table declared with `pgSchema(...)`. A conflicting value is rejected.
- Pass the base table, not an `alias(...)`, and run it once per table. An existing trigger with the reserved name makes the migration fail rather than be overwritten.
- A new observed table, or a replacement table that receives the copied rows, needs its trigger in the migration that creates it. Without a valid trigger, ordinary reads and writes still work, but starting an observation fails.

The SQL creates the function `arc_notify_changes_v1()` in the table's schema and a statement trigger `arc_changes_v1` that publishes the table's current schema and name. Arc accepts the trigger only if it is enabled and calls that function in the same schema as the table. So an in-place change differs from a replacement:

- **Rename in place** (`ALTER TABLE … RENAME TO`): the table keeps its trigger, which now publishes the new name. Do not paste the helper SQL again: its `CREATE TRIGGER` collides with the retained trigger and the migration fails. Confirm in `pg_trigger` that `arc_changes_v1` is still on the table and enabled.
- **Move to another schema** (`ALTER TABLE … SET SCHEMA`): the retained trigger still calls the function in the old schema, which Arc rejects. In the same migration run `DROP TRIGGER "arc_changes_v1" ON "<new schema>"."<table>";`, then paste the helper SQL for the table in its new schema.

In-process observation (the other mode), SQLite and MySQL need nothing in the database. That mode refreshes only on changes the application announces with `notifyChanged` in the same process: a migration or backfill announces nothing, so open observations keep their old snapshot until the next announced change or a new subscription.

## Not supported in this SDK

- Provider-aware add-column and create-table helpers — declare the column type in the Drizzle table and let drizzle-kit generate the SQL.
- Generated JSON validity checks or JSON indexes — write them in a custom migration.
- A schema-purpose connection selector — give the migration script its own credentials and the pools returned to `withDrizzle` only read and write rights.
