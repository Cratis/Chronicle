---
applyTo: "**/*.cs,**/*.ts,**/*.tsx,**/*.go,**/*.kt,**/*.kts,**/*.java,**/*.ex,**/*.exs,**/*.py"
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
  - "**/*.py"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-quality.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code quality

- Keep code that changes together together: group by behavior in applications and by package ownership in libraries. Split at a natural responsibility boundary, never to hit a line or dependency count, and never break a cohesive slice to do it.
- Prefer composition; use a base class only as an intentional extension contract. Use a plain exhaustive branch for a closed set of alternatives and independent strategies only when variants are added independently.
- Keep domain decisions free of transport and storage. Apply authorization and logging at the boundary, and centralize repeated retry and error handling without hiding failures.
- Cross feature boundaries only through published contracts, so a feature's internals stay free to change; never reach through a collaborator for its dependencies.
- Comments explain non-obvious reasons. Keep issue, PR and spec references in change history, not source, because they rot.
