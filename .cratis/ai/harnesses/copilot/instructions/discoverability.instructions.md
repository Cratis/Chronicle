---
applyTo: "**/Documentation/**/*.md,**/Documentation/**/*.mdx,**/src/pages/**/*.astro,**/src/pages/**/*.md,**/src/pages/**/*.mdx,**/src/pages/**/*.html,**/src/content/**/*.md,**/src/content/**/*.mdx"
paths:
  - "**/Documentation/**/*.md"
  - "**/Documentation/**/*.mdx"
  - "**/src/pages/**/*.astro"
  - "**/src/pages/**/*.md"
  - "**/src/pages/**/*.mdx"
  - "**/src/pages/**/*.html"
  - "**/src/content/**/*.md"
  - "**/src/content/**/*.mdx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/discoverability.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Discoverability

Use `cratis-discoverability` (profile `cratis/documentation`) for search and metadata. Drop tweaks that make the page harder to read.

- Call the organization **Cratis** and the umbrella **Cratis Platform**, give a product its full public name on first mention and never write "Cratis.io", so search and assistants resolve one entity.
- Write a distinct title and a unique one-sentence description by hand. Use 120–160 characters on the docs site because strict CI lint rejects lengths outside that range and duplicate descriptions.
- Name link destinations and describe informative images in alt text (`alt=""` only for decoration), so the page works without visual context.
- Keep public pages indexable unless policy excludes them. Do not promise AI index or bulk-export inclusion from a Markdown mirror alone: eligibility differs by export. Use `cratis-llm-friendly-documentation` (profile `cratis/documentation`) to check it.
- Fix the page rather than raising lint baselines or export budgets, which hides regressions.
- Skip keyword stuffing, filler and hidden text because they do not help readers.
- State only facts the source supports: never invent or inflate customers, usage, benchmarks or download counts, and keep private facts out of structured data.
