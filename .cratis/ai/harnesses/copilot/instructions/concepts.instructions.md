---
applyTo: "**/*.cs,**/*.ts,**/*.tsx,**/*.kt,**/*.kts,**/*.java,**/*.go,**/*.ex,**/*.exs"
paths:
  - "**/*.cs"
  - "**/*.ts"
  - "**/*.tsx"
  - "**/*.kt"
  - "**/*.kts"
  - "**/*.java"
  - "**/*.go"
  - "**/*.ex"
  - "**/*.exs"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/concepts.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Concepts

- Type domain values and identities on the member itself, not by conversion in the handler (which skips validation). Flags, counters, enums and technical values stay primitive.
- Use a distinct type, not an alias, wrapping one primitive. Model absence with a nullable concept. In C# use `ConceptAs<T>`. Share only when another slice uses the same meaning.
- Use event-source identity only for history (`EventSourceId<T>` in C#); never carry personal data in it. Mark personal data and secrets at the concept type where supported, otherwise on each field.
- Store and transmit the bare primitive. If it appears as an object, fix declaration or serialization, not consumers. Changing type or format is a stored schema change.

If installed, use `cratis-fundamentals-concept` for SDK syntax.
