<!-- cratis-ai-managed: skills/cratis-discoverability/references/page-checklist.md -->
# Page checklist

## Contents

- Field targets
- Every page
- Docs pages
- Blog posts
- Landing pages
- READMEs
- Before publishing a site change
- Docs-site gates

## Field targets

These are editorial targets unless marked as enforced. Count site suffixes only for rendered titles.

| Field | Target |
| --- | --- |
| Rendered title | Distinguishing term first; aim for at most 60 characters including the suffix. Docs and reference titles often fit in 20-60, blog and landing titles in 50-60. A product name is fine as a README H1. |
| Description | One sentence, at most 160, the point first. The docs site requires 120-160 and fails its lint otherwise |
| Lead answer passage | Where useful, name the subject and answer the reader's question; no fixed length or required opener |
| Heading | Under about 70 characters |
| `og:image` | With `og:image:alt`, width and height; 1200x630 for generated and share cards, 1200x750 for a blog cover so its 16:10 shape is not cropped. Aim for under 200 KB where it preserves legibility; this is not a gate. |

## Every page

- [ ] One reader job. For docs, one page type: tutorial, how-to, reference or explanation.
- [ ] Title unique, distinguishing term near the front, product named.
- [ ] Description written by hand; not the title, not another page's description.
- [ ] The `description` answers what the page is or achieves in one self-contained sentence; the
      first paragraph does too on landing, glossary and README pages. Product index pages make the
      product's purpose clear near the beginning.
- [ ] Canonical names; the first mention uses the full "Cratis X" form.
- [ ] Facts, numbers and comparisons carry a source, and counts also carry a date; nothing beyond
      the claim gate.
- [ ] Links have descriptive text. In docs source, keep relative `.md` or `.mdx` links within
      a product; sync turns them into site routes. Use root-relative published routes across
      products and absolute `https://www.cratis.io/...` URLs from off-site.
- [ ] Images have alt text (empty only when decorative) and a sensible size.
- [ ] Linked from at least two other pages and from the right hub; no orphan.
- [ ] A reader's term is used naturally; keywords are not repeated for ranking and no text is
      hidden from readers to target crawlers.
- [ ] Read aloud once: if it sounds written for a crawler, rewrite it.

## Docs pages

- Edit the owning source, not a synced copy, built page, Markdown mirror or export. Follow the
  page's edit link if ownership is unclear.
- Voice and structure follow `cratis-engineering-docs-authoring`, which wins on any conflict. Let
  the reader's task and page purpose determine the opening and sequence; a concrete scenario is
  useful where it helps explain the problem, not a mandatory first paragraph. Keep the
  self-contained definition or outcome in the frontmatter `description`.
- Write `title` and `description` only. The site generates the browser title, social tags,
  canonical, JSON-LD, breadcrumbs and dates; do not hand-add head tags to one page.
- Product index page: make the product's purpose clear early; use without-versus-with framing only
  where it helps the reader choose.
- Concept page: explain the missing reasoning, choosing the relevant why, when or how rather than
  requiring every topic in a fixed order. H2s such as "What is X" and "When to use X" only where
  they fit. No H1 in the body.
- Tutorial: title names the outcome and starts with a verb; make clear what the reader will have
  running; necessary prerequisites before the affected steps; one visible result per step. State
  compatibility limits when they change what the reader can run, not an author's verification
  date or version diary.
- How-to: the task as the title; goal, necessary prerequisites, numbered steps and a done check.
  Include relevant failure and recovery guidance, and compatibility limits where they affect the
  task.
- Reference: the title is the exact name with its product; state its purpose where needed to use
  the entry; tables and signatures; stable anchors; no generic intro or pitch. Merge or enrich
  near-empty stub pages.
- Glossary: keep terms in two-column term and definition tables; each row becomes a
  `DefinedTerm`, and a term linked to its own page points there.

## Blog posts

- [ ] Title states the topic in the words a reader would search. If the heading needs to stay
      longer, set `seoTitle`: the field has an enforced 60-character maximum before the site
      appends ` | Cratis Blog`. Check the rendered title against the separate editorial target.
- [ ] Series posts use `series` with a `title` and an `order` (zero for the introduction); the
      series name never leads the title.
- [ ] Two-sentence conclusion up front; "when this is the wrong fit" where it applies.
- [ ] Set `authors` from the site's author list (resolve a new author rather than defaulting to
      `cratis-team`) and the real publication `date`. Set `lastUpdated` only for a real revision.
      For matched posts the sitemap uses `lastUpdated` when valid, otherwise `date`.
- [ ] `description` and the card `excerpt` are different sentences.
- [ ] At least one link to the owning docs page on `https://www.cratis.io`.
- [ ] Tags reused from the existing list, no singleton tags; a tag with fewer than three posts
      gets a `noindex` page.
- [ ] A post without a cover gets a generated social card titled from `seoTitle` or `title`; a
      cover replaces it and needs alt text.

## Landing pages

- [ ] One primary term in title, `<h1>` or first paragraph; one-sentence definition above the fold.
- [ ] Brand lines stay, paired with a category term in the title and description.
- [ ] Description differs per page and is not a 300-character paragraph.
- [ ] No testimonials, numbers, customers, prices or maturity claims without owning evidence. The
      company site's brand, messaging, site and page guides set the limits; they are not claim
      approval.
- [ ] If you add a Norwegian page, write it natively, keep established English technical terms,
      pair it with the English page through `hreflang`, and never publish an unreviewed machine
      translation.

## READMEs

- [ ] H1 may be the product name ("Cratis <Product>"); first sentence is the definition (15-35
      words, no logo-only or metaphor opener).
- [ ] Then install, a minimal working example, a link to `https://www.cratis.io/<product>/`,
      license and how it relates to the rest of Cratis.
- [ ] GitHub About text equals the README opener (80-160 characters); website is the docs page;
      topics include `cratis` plus category terms.

## Before publishing a site change

- [ ] Title, description, canonical, Open Graph and JSON-LD present and unique on changed pages.
- [ ] Sitemap lists new indexable routes. Verify `<lastmod>` against real dates where the site
      has them; leave undated entries undated. `robots.txt` is unchanged unless intended.
- [ ] JSON-LD validates; no `HowTo`; no new `FAQPage`.
- [ ] The content is in the raw HTML the server returns, not only rendered by JavaScript.
- [ ] Internal links resolve; no apex `cratis.io` links.
- [ ] A real HTTP 404 for unknown URLs; redirect stubs carry `noindex` and a canonical and stay
      out of the sitemap.
- [ ] The built-site checker passes (`scripts/verify-discoverability.mjs`, or the shared CI
      workflow with `fail-on: error`).

## Docs-site gates

Run these in the docs site's `web` folder after syncing content. Each must exit 0.

| Command | What it enforces |
| --- | --- |
| `npm run lint:seo` with `SEO_STRICT_DESCRIPTIONS=1` | Errors on descriptions outside 120-160 characters and on descriptions shared by two pages |
| `npm run lint:seo` with `SEO_LINT_ENFORCE=1` | Errors when duplicate browser titles within a section exceed the baseline; without it they warn |
| `npm run lint:seo` | Warns when pages without an authored or derivable description exceed the baseline |
| `npm run lint:seo -- --update-baseline` | Records current counts; use it only to lower a baseline after a fix |
| `npm run build` with `LLM_BUDGET_ENFORCE=1` | Fails when any `llms-small.txt` exceeds 400,000 bytes or any `llms-full.txt` exceeds 19,000,000 bytes or any `llms-quick.txt` 15,000 bytes, site-wide or per product or family; without it the build warns |
| `npm run check:links` | Internal links resolve in the built site |

Pull requests run with all three variables set.

- Keep the missing-description and duplicate-title baselines at 0. Never raise a baseline to pass;
  fix the authored metadata or its generator.
- Inspect rendered browser titles, not only frontmatter: the product name stays, language variants
  name their language, and repeated generic titles are distinguished without changing page
  headings.
- Keep `llms.txt` an index and `llms-small.txt` curated starting points with one-line summaries.
  Trim duplication and curation, not human documentation or useful code examples, and never raise
  a budget to hide growth. For export design, use `cratis-llm-friendly-documentation`.
- The built-site checker does not run these gates; run both.
