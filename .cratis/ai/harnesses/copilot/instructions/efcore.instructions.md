---
applyTo: "**/*DbContext*.cs,**/Migrations/**/*.cs"
paths:
  - "**/*DbContext*.cs"
  - "**/Migrations/**/*.cs"
profile: application
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/efcore.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Arc Entity Framework Core

For applications using `Cratis.Arc.EntityFrameworkCore`. `cratis-arc-connect-storage` teaches registration, providers, tenancy and live queries; `cratis-arc-migrate-relational-schema` teaches schema changes.

- Never write an event-owned read model from application code; append events instead, because a replay rebuilds it from the log and drops the write. Only its projection or reducer, or a deliberate reference-data sync, writes it.
- Derive query contexts from `ReadOnlyDbContext` and register them read-only for no-tracking reads and a save guard. The guard does not stop raw SQL, `ExecuteUpdate` or `ExecuteDelete`; use read-only database credentials where writes must be impossible.
- Derive a context that owns current state from `BaseDbContext`. An `OnModelCreating` override calls `base.OnModelCreating` first, or concept conversions and entity maps are lost; put your own configuration after it.
- Put each entity's table, key, index and relationship mapping in exactly one `IEntityTypeConfiguration<T>` class, and expose the entity as a public `DbSet<T>` on every context that uses it: Arc applies a map only to public `DbSet<T>` entity types, shares that one map across all contexts, and fails model creation when two maps target the same type. Keep maps free of tenant or request state, because the model is built once per context type and reused for every tenant. `cratis-arc-connect-storage` shows how to write one.
- Register contexts through Arc's discovery or helpers, not plain EF registration, which skips entity maps, concept query support and per-tenant connection resolution. Design-time creation for migrations needs the same registration, because a directly constructed context silently skips entity maps and scaffolds migrations that diverge from the runtime model.
- Configure options at registration, never in `OnConfiguring`, and never capture tenant or request state in them: contexts are pooled and reused across tenants, and the tenant's connection is resolved when it opens.
- Keep concept-typed properties rather than converting to primitives by hand; Arc converts them in the model and in queries. Let Arc infer the provider from the connection string instead of hardcoding one, which skips Arc's migration SQL generator.
- Do not write migrations for tables a Chronicle projection or reducer owns; its SQL sink creates them, and a column type change needs a replay.
- Never edit or delete a migration once it is committed or applied anywhere; correct it with a new one, because a database that ran it never runs it again.
- Run migrations under the schema connection purpose with credentials separate from the runtime identity, and apply them to every tenant database before deploying code that needs them.
