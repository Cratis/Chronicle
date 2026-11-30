---
applyTo: "**/*.cs,**/*.ts,**/*.tsx,**/*.go,**/*.kt,**/*.kts,**/*.java,**/*.ex,**/*.exs"
paths:
  - "**/*.cs"
  - "**/*.ts"
  - "**/*.tsx"
  - "**/*.go"
  - "**/*.kt"
  - "**/*.kts"
  - "**/*.java"
  - "**/*.ex"
  - "**/*.exs"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-quality.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code quality

- Keep code together when it changes together. In applications, group by behavior; in libraries, match package ownership. Split by responsibility, not by line count.
- Prefer composition to inheritance. Use a base class when it is an intentional extension contract, not just to borrow implementation.
- Keep domain decisions independent of transport and storage. Apply authorization and logging at the boundary; centralize repeated retry and error handling without hiding failures.
- Keep private helpers with their owner. Cross feature boundaries through published contracts; do not depend on unrelated internals or reach through a collaborator for its dependencies.
- Comments explain non-obvious reasons. Put issue, PR and spec references in change history, not source comments.
