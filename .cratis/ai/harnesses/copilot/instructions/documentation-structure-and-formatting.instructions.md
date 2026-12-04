---
applyTo: "**/Documentation/**/*.{md,mdx}"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/documentation-structure-and-formatting.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Documentation structure and formatting

For product pages synchronized into Starlight, use the **cratis-engineering-docs-authoring** site-format reference. [Editing Cratis Documentation](./editing-cratis-docs.instructions.md) owns the edit and verification loop.

- Sync derives `editUrl` and carries `sidebar` and `tableOfContents` when set. Do not assume arbitrary site frontmatter survives sync.
- Product navigation comes from `toc.yml`. Use one landing per route (`<folder>.md[x]` or `<folder>/index.md[x]`, not both). Verify generated routes and sidebar after structural changes; no broken entries.
- Prefer `.md`, including for native asides, tables and diagrams. Use `.mdx` only when a component earns its cost: the Markdown export drops imports and unsupported JSX; check that it retains the intended information. Use the actual installed public component exports; inspect props, slots and icons before authoring. Preview both themes for visual changes.
- Preserve meaningful frontmatter, paths and inbound links. Check built link targets.
