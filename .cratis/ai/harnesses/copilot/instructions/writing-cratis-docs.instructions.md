---
applyTo: "**/Documentation/**/*.md,**/Documentation/**/*.mdx,**/web/src/content/docs/**/*.md,**/web/src/content/docs/**/*.mdx"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
  - "**/web/src/content/docs/**/*.md"
  - "**/web/src/content/docs/**/*.mdx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/writing-cratis-docs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Writing Cratis documentation

Before drafting, use the `cratis-documentation-writing` skill for the reader's goal and page type and the `cratis-engineering-docs-authoring` skill for evidence and explaining code.

- Teach the latest released default first; show manual registration only when discovery cannot cover the case, because readers copy the first example.
- Explain what the reader cannot see (wiring, the effect of a call, the hand-off to another component); do not narrate self-evident code.
- Show an observable result before introducing the next concept so readers can tell whether the step worked.
- Put each limitation beside the action it affects so readers see it before acting; skip stock warnings and closing lists of limitations.
- Never invent customer stories, personal experience or quotes; recommend only with a source-backed reason.
- Check a UI page by running its steps on a seeded system; a screenshot proves rendering, not comprehension.
- Get a fresh-context reader review for new or materially changed journeys to spot unstated prerequisites; report when it is unavailable.
