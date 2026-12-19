---
applyTo: "**/for_*DbContext*/**/*.cs, **/for_*/**/*DbContext*.cs, **/for_*/**/*db_context*.cs, **/for_*/**/*database*.cs"
paths:
  - "**/for_*DbContext*/**/*.cs"
  - "**/for_*/**/*DbContext*.cs"
  - "**/for_*/**/*db_context*.cs"
  - "**/for_*/**/*database*.cs"
profile: application
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/efcore.specs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# EF Core specs

- Prove `DbContext` query behavior against a real, isolated SQLite in-memory database, never a substituted `DbSet`: only a real provider proves query translation. Keep its connection open through setup and assertions (closing it drops the database) and dispose it afterward.
- Simulate a database failure only at the write boundary the caller actually uses (`SaveChanges` or `SaveChangesAsync`; configuring the other does nothing), then await the caller and assert the refusal or recovery it promises.
- Report production-provider behavior and migration compatibility as unverified: SQLite proves neither. Rehearse migrations with `cratis-arc-migrate-relational-schema`.

Mechanism: `cratis-specifications-exercise-backend` (relational reference).
