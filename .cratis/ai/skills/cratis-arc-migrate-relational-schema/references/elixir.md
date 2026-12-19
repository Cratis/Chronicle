<!-- cratis-ai-managed: skills/cratis-arc-migrate-relational-schema/references/elixir.md -->
# Migrate a relational schema in Elixir

Not supported in this SDK: Arc for Elixir has no relational mapping or migration helpers. A relational table is owned by another service or by an application-owned adapter outside Arc. Change it with that owner's migration tool, following the default path and ordering in the skill, and apply the migration before deploying Elixir code that selects the new column. If another service owns the table, ask its owner for the change and query through that service.
