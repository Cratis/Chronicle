---
applyTo: "**/*DbContext.cs,**/Migrations/**/*.cs"
paths:
  - "**/*DbContext.cs"
  - "**/Migrations/**/*.cs"
profile: application
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/efcore.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Arc Entity Framework Core

Applies to applications using `Cratis.Arc.EntityFrameworkCore`.

- Use `ReadOnlyDbContext` for feature-owned read models; ordinary `SaveChanges()` and `SaveChangesAsync(cancellationToken)` calls throw. This does not replace database write permissions. Change projected state through events, not through the read context. Use `BaseDbContext` for a context that intentionally owns writable state.
- Keep related entities in one focused context. Configure the shared connection string through `WithEntityFrameworkCore`. Discovery is on by default and registers public `BaseDbContext` subtypes when that string is set.
- For a context with its own connection or options, opt out with `[IgnoreAutoRegistration]`. Register it with `AddReadOnlyDbContextWithConnectionString<T>` for read models or `AddDbContextWithConnectionString<T>` for writable state. To scan only selected assemblies for read models, use `AddReadModelDbContextsFromAssemblies` with an options callback or `AddReadModelDbContextsWithConnectionStringFromAssemblies` with a shared connection string. Disable broad discovery when using assembly scanning instead.
- Use `UseDatabaseFromConnectionString` for Arc’s provider inference and migration SQL generators.
- Keep concept properties strongly typed. When registering a context using plain EF Core, enable Arc's concept query support with `AddConceptAsSupport()` if the context queries concepts. Do not duplicate the setup in Arc-managed registration. Use `[Json]` for Arc-managed JSON columns.
- For live read models, use `DbSet` observation: `Observe` for collections, `ObserveById` for a key and `ObserveSingle` for one matching row. Follow the Arc documentation for supported keys, absence/deletion behavior and provider-specific setup. For migration generation, rehearsal, application or rollback, use **cratis-arc-migrate-relational-schema**. Migration runner, design-time factory and folder layout are not Arc conventions.
