---
applyTo: "**/*.cs"
paths:
  - "**/*.cs"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-quality.csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code quality — C#

Follow [Code Quality](./code-quality.instructions.md) and the **cratis-engineering-csharp-conventions** skill. Keep public result shapes stable. Use an explicit strategy when implementations actually vary independently; prefer a clear, exhaustive switch for a closed set.

Keep projections free of effects. For an Arc command that must select immediate work, see **cratis-arc-declare-operation**. Durable effects belong after commit; see the `reactors` rule.
