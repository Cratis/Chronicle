---
applyTo: "**/*.cs"
paths:
  - "**/*.cs"
---
<!-- cratis-ai-managed: rules/code-quality.csharp.md -->

# Code quality — C#

Follow [Code Quality](./code-quality.md) and the **cratis-engineering-csharp-conventions** skill. Keep public result shapes stable. Use an explicit strategy when implementations actually vary independently; prefer a clear, exhaustive switch for a closed set.

Keep projections free of effects. For an Arc command that must select immediate work, see **cratis-arc-declare-operation**. Durable effects belong after commit; see the `reactors` rule.
