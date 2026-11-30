---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/cratis-folder-is-configuration.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# `.cratis/` is configuration

Keep tool settings, manifests and the AI corpus here; never write deliverables or scratch work here. Put source, generated code, docs, tests, migrations and artifacts in their project-owned folders. Put plans, handoffs and scratch files in `.ai-work/`.

Put new Screenplay models with existing project-owned `.play` files, otherwise under `Source/`, `src/` or a root `Screenplay/` directory. An existing configured model in `.cratis/screenplay/` may be read in place; do not add new deliverables there. If a request names `.cratis/` for a deliverable, use the project location and say so.

Never hand-edit the installed corpus in a consuming repository. See [Shared AI distribution](./ai-distribution.instructions.md).
