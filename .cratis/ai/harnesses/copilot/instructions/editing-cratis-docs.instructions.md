---
applyTo: "**/Documentation/**/*.{md,mdx}"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/editing-cratis-docs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Editing Cratis documentation

Edit the owning product repository, never the synchronized copy under `Documentation/web/src/content/docs/`. The Documentation site's `web/scripts/sync-content.mjs` (`PRODUCTS`, including `familySources`) maps product ownership; site-level content outside synchronized paths is owned by Documentation.

- Update the related `toc.yml` and inbound links when adding or moving a product page. Preserve published routes or add a redirect through the site's mechanism. Do not redesign navigation as a side effect of editing a page.
- Run the owning repository's local documentation gate if present. For site rendering or cross-product links, run `npm run check` from `Documentation/web`. Distinguish missing tools or unrelated sibling failures from passed checks.
- Use `npm run dev` there for light/dark preview. Restart the dev server after a build or check if preview becomes stale. See [Documentation Structure and Formatting](./documentation-structure-and-formatting.instructions.md) for authored format.
- A product merge or `build-docs` dispatch is not a deployment verdict. Verify the deployed page before claiming it is live.
