---
name: cratis-arc-migrate-relational-schema
description: Use when generating, reviewing or deploying a migration for relational tables that an Arc application reads, writes or observes, such as adding, tightening, renaming, retyping or removing a column or table. Not for changing the shape of stored Chronicle events (use cratis-chronicle-evolve-event) and not for first binding a table or choosing its connection (use cratis-arc-connect-storage).
---
<!-- cratis-ai-managed: skills/cratis-arc-migrate-relational-schema/SKILL.md -->

# Migrate a relational schema without losing existing rows

## Contents

- How it behaves at runtime
- Default path: expand first
- Other changes
- Rename or change a representation
- Credentials
- Change notifications
- Arc migration capabilities
- Stop when

A migration changes the physical database. Arc maps, queries and observes relational tables but never creates or alters tables or columns and never applies a migration, at startup or on a request; changing an application mapping alone does not upgrade a deployed table. The owning application generates, reviews and applies each migration with its own migration tool, model and database provider. The only database objects an Arc SDK may install itself are change-notification objects for observed queries (see Change notifications).

Use a migration when a deployed table must change. Use `cratis-chronicle-evolve-event` instead when the stored thing is an event. A document store needs no relational migration (see `cratis-arc-connect-storage`).

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## How it behaves at runtime

- The running application assumes the schema already matches its model. Code that maps a column the database lacks fails when the query or write runs, not when the migration was skipped.
- During a rollout old and new instances share one schema and can write the same rows at the same time; so can the previous version after a rollback. Every step must be compatible with every version that may still run.
- With a database per tenant, each database has its own migration history. Success in one proves nothing about the others.
- A database default fills existing rows with a value; it is not a domain backfill and can assert a fact that was never recorded.
- An observed query sees changes made by other processes only through notification objects in the database. When the runtime identity may not change the schema, those objects must come from a migration.
- Creating a schema straight from the current model, without migrations, never upgrades an existing database and never exercises a migration. It proves nothing about an upgrade; do not rehearse with it or mix it with a migration-managed database.
- A migration that has been applied to any shared database, or merged for others, is immutable: the tool matches its identifier against each database's history, so an edited copy is skipped or rejected where the original already ran. Correct it with a new migration; regenerate or delete only a migration that exists only on your machine.

## Default path: expand first

Names are illustrative. Suppose a delivery can now have a dispatch note. Historical deliveries have no note; an empty string would incorrectly assert that one was recorded.

1. Add an optional dispatch note to the model for the existing deliveries table. Confirm the migration tool sees the same context, provider, tenant mapping, conversions and identifier storage as the running service; otherwise it proposes unrelated changes.
2. Generate the migration from that model. Inspect the model diff and generated SQL: expect a nullable column on the intended table and schema. Stop on unrelated key changes, missing tenant columns or a rename represented as a drop and an add.
3. Start a disposable copy at the previous migration with representative rows. Record a delivery key and tenant. Apply the migration and check the database's migration history. From a fresh session read the same delivery with no note, then write and read back a note. Rehearse on each target provider.
4. Name the exact rollback target: the migration deployed before this one, by its identifier. On the copy, roll back to it, confirm the history ends there, and read the recorded delivery with the previous application version. Rolling back drops the column and destroys new notes: if those must survive, plan to roll back the application only, and test the previous application version reading and writing that delivery against the expanded schema. Verify backup restoration before deploying.
5. Apply the reviewed migration from the deployment, with credentials that may change the schema, before deploying code that requires the column. For separate tenant databases, check migration history in **each database**; stop rollout on the first failure.

## Other changes

Choose the order by what the running code selects; each row is separate deployments.

| Change | Order |
| --- | --- |
| Add an optional column | Migrate, then deploy the code that maps it (the default path). |
| Make a column required | Deploy writers that always supply it, backfill from an agreed source, verify no rows (including concurrent inserts) lack a value, then apply the constraint in its own migration. |
| Remove a column | Deploy code that no longer maps it; once no running instance or rollback target maps it, drop it in its own migration. |
| Rename a column | Follow Rename or change a representation. Never accept a generated drop-and-add, nor an in-place rename while an instance or rollback target that uses the old name can run. |
| Change a column's type or storage | Follow Rename or change a representation. This includes a different identifier, JSON or value encoding, even when the declared SQL type stays the same. |
| Add a unique index or constraint | Deploy writers that cannot create duplicates, find and resolve existing violations, then add it in its own migration. |
| Create a table | Migrate, then deploy the code that reads or writes it. If its queries are observed, install its change-notification objects in the same migration. |
| Rename or move an observed table | Move the data as for a column. A replacement table needs its own change-notification objects in the same migration; an in-place rename or move keeps the old ones (see Change notifications). |

Wrapping a primitive property in a concept (a named value type), or unwrapping it, is meant to keep the stored underlying value: expect no column change, and treat any generated type change as a storage change.

## Rename or change a representation

While old and new versions overlap, and for as long as a rollback is possible, both representations must hold the current value. Backfilling once and then switching loses writes: an old instance updates the old column after the backfill, the new version reads a stale value, and dropping the old column destroys the newer one.

1. **Expand.** Add the new column, nullable, in its own migration.
2. **Write both.** Deploy code that writes both representations on every insert and update, converting as needed, and still reads the old one. Wait until every running instance is this version.
3. **Backfill.** Convert rows written before step 2, in batches.
4. **Verify parity.** Query for rows where the new value is missing or differs from the converted old one; the count must be zero.
5. **Switch reads.** Deploy code that reads the new representation and still writes both, so a rollback to the step 2 version finds current data in the old column. Check parity again.
6. **Contract.** Once no running instance or rollback target reads the old representation, deploy code that stops writing it, then drop it in its own migration with a verified backup.

When the code cannot write both, a database trigger that copies each write between the representations is the alternative; it is application-owned schema and is reviewed like any migration. Otherwise stop every writer for the cutover: copy, verify parity, deploy the version that uses only the new representation, then resume writes. Rolling back past that point needs the reverse copy.

## Credentials

Keep the right to change the schema away from the running application: apply migrations with a separate migration identity, and give the application only the read and write rights its queries and commands need. With a database per tenant, the deployment step selects each tenant explicitly, migrates it and verifies it before moving on. Asking Arc's connection resolution for a schema-purpose identity is C#-only; see Schema-purpose connections in your language reference.

## Change notifications

Where an SDK observes changes across processes, it relies on objects in the database: a notification trigger per observed table on PostgreSQL, Service Broker on SQL Server. An SDK may try to install them at runtime and only log a warning when the runtime identity lacks the rights; the query then still answers, but changes from other processes go unnoticed. Another SDK only returns the SQL for you to place in a migration, and fails an observation whose objects are missing or incompatible. Once schema rights are withheld from the runtime, install these objects in a migration or deployment step, and verify that a change committed from another session refreshes an already-open observed query.

Where an SDK's notifier is process-local, saving does not refresh an observation: it refreshes only when application code publishes the change for that model and tenant after a successful write. A migration, a backfill or a write from another process publishes nothing, so open observations keep the old data until the next published change or a new subscription.

Renaming or moving an observed table in place keeps its triggers. Depending on the SDK they keep working under the new name, keep notifying under the old name, or make a reinstall fail; a replacement table has none. Inspect the existing triggers before installing new ones. Exact names and SQL: see Change notifications in your language reference.

## Arc migration capabilities

The SDKs differ here; each group names the SDK that has it. Any other SDK declares column types in its own mapping or migration tool (see your language reference).

### Provider-aware column helpers (C# only)

The helpers describe operations for the migration tool to translate, not changes run on application startup. Each picks the physical type from the migration's active provider: PostgreSQL, SQL Server or SQLite; any other provider fails. Choose the table-creation form for a new table and the add-column form for an existing table; the latter takes the column name, table and optional schema. Every form returns the migration tool's own operation, so further annotations can be added. Exact names and type mappings: see Column helpers in your language reference.

| Column | Forms | What to choose and when |
| --- | --- | --- |
| String | create, add | Text. Optionally a maximum length (bounded on PostgreSQL and SQL Server; always unbounded text on SQLite), nullability and a database default. |
| Number | create, add | Any numeric type; the physical type follows the required range and precision, and a numeric type without a mapping falls back to a plain integer. Optionally nullability and a database default. Check the generated type for decimals, unsigned and wide values. |
| Boolean | create, add | Flags. Nullability and the database default are independent, and the default is false unless changed: existing rows get false, not null. |
| Auto-increment | create, add | A database-generated integer, always non-null, with the provider's identity annotation but no primary key. On SQLite it generates values only as the table's single-column primary key, and an existing SQLite table cannot gain one by adding a column: rebuild that table in a reviewed migration. On PostgreSQL and SQL Server check the values given to existing rows on a copy. |
| GUID | create, add | An identifier, optionally non-null. The declared type and the model's stored representation are configured separately and can differ on SQLite; confirm both before writing to an existing column. |
| Offset date and time | create, add | A timestamp with offset, optionally non-null. Test round-trip and ordering on the target provider. |
| JSON | create, add | A structured property stored as one always non-null JSON column; no nullable or default option, so stage the change for a populated table. |
| Point | add only | A location. |
| Line string | add only | An ordered path. |
| Polygon | add only | A boundary. |

String, number, boolean, GUID, offset timestamp and geometry columns allow nulls unless configured otherwise. Geometry selects a shape with SRID 4326 on PostgreSQL, geography on SQL Server and text on SQLite; it does not install a spatial converter. A shape the model stores as a JSON string needs a string column instead. Verify a write and a native query, not just the table definition.

### Other C#-only capabilities

See your language reference for names.

- **JSON property marker** — marks a structured property for storage as one JSON value; the model then maps it to the provider's JSON type. Only reference types (a class, record or collection) qualify; a value type fails when the model is built. SQL Server's generated check accepts only a JSON object or array, so a value that serializes to a bare string, number or boolean is rejected on write: store an object or array in a column validated on every provider. Use it with the JSON column form; a generated migration declares a plain column without validation.
- **JSON column marker** — an annotation on an added column that Arc's provider-specific SQL generators recognize. The JSON form sets it; set it yourself on a column you add another way (for example nullable, to stage a populated table) to keep the validation.
- **JSON-aware SQL generators** — Arc's connection-string provider selection registers the matching one; a hand-configured provider, including in design-time context creation, must register it. Adding a JSON column to an existing table then emits a validity check on SQLite and SQL Server, and a validity check plus a GIN index on PostgreSQL. Creating a table with a JSON column emits the check only on SQLite. Inspect the actual SQL; do not infer validation or indexing from a property type alone.
- **Provider detection** — reports which supported provider a migration, or a running context, targets. Branch provider-specific SQL inside one migration on it.
- **Schema-purpose scope** — makes connections opened inside it resolve a schema-changing identity through Arc's connection resolution; wrap only the migration.
- **Explicit tenant scope** — selects the tenant whose database connection resolution returns, outside any request; use it in a deployment step that migrates each tenant database.

### Column codecs and change-trigger SQL (TypeScript only)

The table declaration owns each column's type and the migration tool generates SQL from it. A codec fixes both the SQL type and how values are encoded; a dialect wrapper turns it into a column. Exact names: see Column types and Change notifications in your language reference.

- **Concept codec** — stores a string-, number- or GUID-backed concept as its primitive. The concept must declare its primitive type, which must match the kind requested. A string concept on MySQL can take a length, for an indexed column instead of unbounded text.
- **GUID codec** — a native UUID on PostgreSQL, canonical text on MySQL and SQLite.
- **Date-only, time-only and time-span codecs** — date and time types where the dialect has them, text otherwise; a time span is always text.
- **JSON codec** — a structured value checked by your validator on every read; it adds no validity check or index to the database.
- **Custom codec** — your own SQL type with write and read conversions, for a value no built-in codec covers.
- **Dialect column wrappers** — one each for PostgreSQL, MySQL and SQLite; the SQLite wrapper stores date and time as text.
- **Change-trigger SQL** — returns the PostgreSQL function and trigger for one observed table, to paste into a custom migration; required before cross-process observation can start on that table.

Changing a codec can change the SQL type, the stored encoding, or both, and the generated diff shows only a type change. Compare the two independently and treat a change in either as a representation change.

## Stop when

- The generated migration contains changes the model edit does not explain.
- A migration that has already been applied or shared needs a change: write a new migration instead.
- A required column has no agreed backfill source.
- A rename or type change would drop the old representation before parity is verified, or while a running instance or rollback target still uses it.
- Rollback would destroy data that must survive and no compatible old-code path has been tested.
- Any tenant database fails or is missing from the migration history check.
- Observed queries must see changes from other processes, the runtime identity cannot install the notification objects, and no migration does.

Read [provenance](references/provenance.md) when checking attribution.
