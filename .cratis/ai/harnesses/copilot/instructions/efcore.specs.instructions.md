---
applyTo: "**/for_*/**/*.cs, **/when_*/**/*.cs"
paths:
  - "**/for_*/**/*.cs"
  - "**/when_*/**/*.cs"
profile: application
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/efcore.specs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# EF Core specs

For direct `DbContext` query behavior, use an isolated SQLite in-memory database. Keep its connection open through setup and assertions; dispose it afterward. For meaningful database failures, arrange the specific failure at the write boundary and assert what the caller observes.

SQLite does not prove production-provider behavior or migration compatibility. Rehearse migrations with **cratis-arc-migrate-relational-schema**. For event-sourced command and read-model outcomes, use **cratis-specifications-exercise-backend**.
