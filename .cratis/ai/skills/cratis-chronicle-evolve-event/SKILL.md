---
name: cratis-chronicle-evolve-event
description: Use when evolving a stored event shape without breaking history or deployed readers, or planning an explicitly authorized historical repair. Not for changing a relational schema (use cratis-arc-migrate-relational-schema).
compatibility: A supported application client and access to the intended kernel.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/SKILL.md -->

# Preserve the meaning of a stored generation

For changing a relational schema, use `cratis-arc-migrate-relational-schema` (installed with `cratis/arc/ef-core`) if available.

Keep the deployed event type ID. Give the changed shape its own generation and retain the previous shape. Specify both mappings; a split or default is not automatically reversible. Do not rewrite old history to make a current reader pass.

- C# (`.csproj`): [define the C# migration](references/csharp.md).
- Node server (`package.json`): [register the Node target/source pair](references/typescript.md).
- Kotlin (`.kt`): [map properties with Kotlin references](references/kotlin.md).
- Java (`.java`): [map the Java class pair](references/java.md).
- Go (`go.mod`): [register adjacent Go generations](references/go.md).
- Elixir (`mix.exs`): [declare both Elixir directions](references/elixir.md).
- Python has no released application client: [keep generation mapping in the producer boundary](references/python.md).
- Choose [the deployed-reader check](references/deployed-readers.md) when existing .NET consumers must stay live during rollout.
- Choose [bulk historical repair](references/bulk-repair.md) only for an explicitly authorized correction that generation mapping cannot express.

Store an old-generation example before introducing the new mapping. Check an upcast read, delivery to a reader pinned to the earlier shape, and replay across the boundary. Registration starts historical backfill for the default namespace’s event log only. Confirm the new representation is readable in every affected namespace and sequence before switching consumers. Registration acceptance is not proof that backfill finished. If no mapping preserves required business meaning, stop for a contract decision.
