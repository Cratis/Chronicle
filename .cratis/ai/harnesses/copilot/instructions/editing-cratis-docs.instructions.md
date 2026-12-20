---
applyTo: "**/Documentation/**/*.md,**/Documentation/**/*.mdx,**/web/src/content/docs/**/*.md,**/web/src/content/docs/**/*.mdx"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
  - "**/web/src/content/docs/**/*.md"
  - "**/web/src/content/docs/**/*.mdx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/editing-cratis-docs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Editing Cratis documentation

Use `cratis-documentation-writing` for site ownership and publication.

- Edit the owning product’s authored page, not its synchronized site copy, because sync overwrites it. Edit site-owned pages in the site itself.
- Add or move a product page together with its `toc.yml` entry and inbound links, and keep the published route working or redirect it, because readers and search hold old URLs. Do not restructure navigation or publish as a side effect.
- Before calling a page done, run the owner's documentation gate (commonly `Documentation/verify-markdown.sh`) and, for rendering or cross-product links, `npm run check` from the Documentation site's `web/`. Report which checks ran; a skipped tool or unrelated sibling failure is not a pass.
- Check the deployed page before calling it live: a merge is not a successful deployment from the site’s `main`.
