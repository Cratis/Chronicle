---
name: cratis-arc-connect-storage
description: Use when choosing and connecting the document, relational or graph store that an Arc backend's queries and command lookups read, including per-tenant placement, in any Arc SDK; this is the cross-SDK store-selection entry point. For Node server storage setup use cratis-arc-storage-typescript; for JVM Spring Data setup use cratis-arc-spring-data-kotlin. Not for changing a relational schema (use cratis-arc-migrate-relational-schema).
compatibility: Requires an Arc backend and access to the read-model store.
---
<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/SKILL.md -->

# Connect a query to its read-model store

A storage binding connects a model to the physical data its writer maintains. It does not create a projection, move records, or grant tenant membership. For Chronicle views, locate the projection's output, not the event log. For application-owned records, locate the collection or table the command writes.

This skill decides which store and destination a model reads, for every SDK. Where an SDK's specialist skill is installed, it owns the setup detail: `cratis-arc-storage-typescript` for Node servers, `cratis-arc-spring-data-kotlin` for JVM Spring applications. Without one, your language reference covers the setup. Tenant selection and membership belong to `cratis-arc-isolate-tenant`.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. Identify the writer's server, database, collection or table, key representation and field naming. Inspect one existing record without changing it.
2. Register the matching integration once during host setup. Bind a typed collection for documents; choose a relational mapping only for a table, or a graph session only for a projected graph. Supply credentials through deployment configuration.
3. Resolve the binding inside the admitted execution context. The host selects the active tenant by who chooses it (a header when the caller switches among memberships, a verified claim when the identity provider assigns it), and membership must be checked before storage resolves; set both up with `cratis-arc-isolate-tenant`. Never pick storage from a tenant value in query or command arguments, because that bypasses the membership check. Pass the binding to the query rather than constructing another client.
4. Read a known ID through `cratis-arc-expose-query`. Verify placement for the named default tenant and, where the SDK accepts an unset tenant, for an unset tenant too (both must reach the same destination, which is the bare base under the default naming convention; an SDK that requires a tenant must refuse the unset case, not fall back). Also verify at least two named tenants (each its own destination). Check the physical database or collection each one reads and writes, not just the resolved tenant ID, and repeat with the same known ID and different values in the named tenants; each must see only its own value. If any returns no match, compare physical destinations first, then field names and key encoding. A successful startup tests neither.

## Document bindings

- **Server and database** — select the writer's deployment and base database; override the database-name resolver to match existing names; for per-tenant servers or credentials use connection resolution where the SDK has it, otherwise a tenant-aware server resolver where one exists (the language reference says which applies).
- **Client ownership** — reuse a configured client where the host owns its lifetime; otherwise let the integration manage the connection.
- **Collection binding** — register the model or bind an explicit physical collection name when discovery would select a different one.
- **Naming policy** — align collection names, pluralization and stored property names with existing documents; changing a policy does not rename stored data.
- **Value mapping** — match the stored ID, scalar concepts, nested values and derived types. Use a codec or model mapping rather than reshaping documents after retrieval.
- **Convention customization** — supply class maps, convention packs or pack filters for exceptional types; exclude a type from conventions only if its own mapping is complete.
- **Topology** — request a direct connection only when connecting to one server is intentional; it does not add change-stream support.
- **Pool size** — bound pooled connections when many tenant destinations or identities are active.
- **Resilience** — configure automatic recovery where available; do not replace a failed tenant lookup with the default database.
- **Diagnostics** — enable command-body logging only when the contents are safe to expose.
- **Named sinks** — resolve the database for the read-model type when projections target different sinks, rather than substituting the host's default database.
- **Selection** — read matching documents, one match or a specific ID; use the native collection for provider-specific filters, pipelines and indexes.
- **Row access** — apply the admitted row filter before counting or paging. Where Chronicle owns encrypted documents, use the release-aware reader rather than decoding ciphertext as application data.
- **Resource limits** — bound retained rows and bytes, operation duration, watched databases, subscribers and queued invalidations when sizing a renderer or watcher.
- **Paging** — apply allowed sort fields and paging in storage; bound the page size rather than loading the collection first.
- **Observation** — watch a selection or ID for a live query; bound snapshots and verify the topology supports notifications. Observe joined collections when a change on either side affects the result.
- **Command model lookup** — use the integration's read-model resolver when a command needs persisted state by identity.
- **Document writes** — insert, replace, update or delete through the application's write path only for application-owned documents. Never repair a projection by writing to its output.

## Conditional connection resolution

- **Destination** — keep a fixed connection unless placement depends on context. For deterministic placement use a template; use HTTP for a platform-owned directory or a custom resolver for application logic.
- **Identity** — resolve credentials separately when the destination stays fixed but credentials rotate. Keep resolver authentication distinct from database authentication.
- **Caching** — set the resolution lifetime to suit credential expiry; invalidate a rejected identity instead of logging the resolved connection.
- **Purpose** — distinguish runtime and schema access when they need different permissions; resolution selects a destination, it does not migrate it.

## Relational bindings

- **Provider** — register the provider and connection for the existing schema; use a tenant-specific connection factory or persistence unit when databases differ.
- **Model discovery** — discover mapped contexts or register an explicit context, entity or model-to-table pair when selection must be restricted.
- **Read-only context** — choose a read-only binding for query-only access; use a writable context only on the owning write path.
- **Column conversion** — map scalar concepts and structured JSON to their physical columns, customizing converters when the stored representation requires it.
- **Reads** — select by predicate or key, applying sort and pagination before materialization.
- **Upsert** — distinguish tracked changes requiring save from immediate native writes when the application owns the rows.
- **Observation** — configure notifications for the actual provider and writer; a local announcement alone cannot detect writes by another process.

## Graph bindings

The Arc Neo4j integration is C#-only.

- **Placement** — match server, event store, prefix and namespace to the graph writer; customize database or namespace resolution only if the writer does too.
- **Database mode** — use the writer's per-namespace database or its shared database. In shared mode, scope every traversal to the namespace; supplying the parameter alone does not filter results.
- **Session** — use a scoped read session for projected data; open and dispose a write session only for application-owned data.
- **Parameters and results** — convert domain parameters and map rows to typed results; use a raw cursor when streaming driver records is required.
- **Graph views** — register the graph-view adapter when a declared Chronicle graph view, rather than handwritten Cypher, defines the traversal.
