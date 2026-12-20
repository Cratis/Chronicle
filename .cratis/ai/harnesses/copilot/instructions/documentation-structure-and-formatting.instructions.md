---
applyTo: "**/Documentation/**/*.md,**/Documentation/**/*.mdx,**/web/src/content/docs/**/*.md,**/web/src/content/docs/**/*.mdx"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
  - "**/web/src/content/docs/**/*.md"
  - "**/web/src/content/docs/**/*.mdx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/documentation-structure-and-formatting.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Documentation structure and formatting

Use `cratis-engineering-docs-authoring` for site format; product lint alone does not prove the site can publish the page.

- Set a `title` and `description` in frontmatter so sync need not infer them. Use `sidebar` and `tableOfContents` for navigation overrides; sync drops other authored keys.
- Write no body H1, because the title renders as the H1; start sections at H2.
- Use `.md` unless a component import or JSX needs `.mdx`. Keep essential instructions in prose because Markdown mirrors can omit component output.
- Use only `note`, `tip`, `caution` and `danger` asides (`:::caution[Title]`); any other variant fails lint.
- Leave no `TODO`, `FIXME`, `TBD` or placeholder text in prose; lint fails it.
- Use relative `.md`/`.mdx` paths or trailing-slash directories within a product and root-relative routes across products so the site can resolve them. Never link to those pages by absolute site URL or GitHub file-viewer URL: both bypass the internal-link check. Use no `xref:`; sync reduces it to text.
- Keep one landing per route: `<folder>.md[x]` and `<folder>/index.md[x]` collide.
- Tag every code fence with its language; product markdown gates fail an untagged fence.
