---
name: cratis-discoverability
description: Use when checking or fixing how a Cratis docs page, blog post, landing page, README, package or repository is found and identified by search engines and AI assistants - titles, descriptions, canonical names, structured data, robots and sitemaps, the docs site's SEO and export-size gates, package metadata and adoption claims. Not for designing llms.txt exports or Markdown mirrors (use cratis-llm-friendly-documentation), page structure (cratis-engineering-docs-authoring), voice, length or promotion.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-discoverability/SKILL.md -->

# Discoverability before you publish

## Contents

- What discoverability is
- How it behaves
- When to use it
- Default path
- Capability catalog
- Pitfalls

## What discoverability is

Search engines, answer engines and AI assistants decide what a page is and who publishes it from
a few signals in the HTML the server returns: the `<title>`, the meta description, the canonical
URL, one `<h1>`, headings and link text, JSON-LD structured data, robots directives, the sitemap
and the site's `llms.txt`. Package registries and GitHub show a package description, a project
URL and the repository About text. Consistent names and stable `@id`s let them resolve "Cratis
Chronicle" to one entity instead of several.

Discoverability is a property of good content: a clear definition, an honest title, one name per
thing and working links. Readability wins. If a fix makes the page worse to read, drop the fix
and say so.

## How it behaves

- Crawlers read the raw HTML. Text that only client-side JavaScript renders may never be indexed.
- The title and description become the search snippet. Long ones are truncated; duplicates make
  pages compete with each other.
- The canonical URL names the original. Links and copies on other hosts credit that URL.
- `noindex` (a robots meta tag or an `X-Robots-Tag` header) removes a page from the index.
  Disallowing it in `robots.txt` only stops crawling; the URL can still be listed.
- JSON-LD tells machines the page's type, subject and publisher. Markup that contradicts the
  visible page, or does not parse, is ignored or penalized.
- The docs site generates the head from frontmatter. Authors write `title` and `description`;
  the site adds the ` | Cratis` suffix, contextual and hub titles, Open Graph and Twitter tags,
  the canonical on `https://www.cratis.io`, JSON-LD and breadcrumbs. The sitemap gets `<lastmod>`
  where the built page supplies `dateModified`. Fix generated output in the site's head and metadata code,
  never by hand-adding tags to one page.
- The blog uses `seoTitle` for the browser title when present and keeps `title` as the visible
  heading. Its sitemap adds dates for matched posts only. Tag pages with fewer than three posts
  are `noindex` and left out of the sitemap. Each deploy notifies IndexNow.

## When to use it

Use it on a finished draft before publication, or when a discoverability check fails: docs pages,
blog posts, landing pages, READMEs, package and repository metadata, member profiles and built
static sites.

Use another skill when the job is:

- designing `llms.txt`, Markdown mirrors or bounded exports: `cratis-llm-friendly-documentation`;
- drafting or restructuring a docs page: `cratis-engineering-docs-authoring`;
- planning a reader journey or series: `cratis-documentation-writing`;
- revising voice or stock phrasing: `cratis-writing-voice-and-cadence`;
- choosing length or where to split: `cratis-content-length`;
- launches, channels and distribution: `cratis-developer-marketing`.

## Default path

1. Locate the owning source before editing: product prose and snippets belong to their product
   or SDK; cross-product guidance belongs to the docs site. Synced pages, built HTML, mirrors and
   exports are outputs. Identify the content type and the reader's one job.
2. Write or fix the title and the one-sentence description by hand, using canonical names. Read
   [entity definitions](references/entities.md) for names, definitions and shared identifiers.
3. Apply the [page checklist](references/page-checklist.md) for field targets, per-type checks and
   docs-site gates. For registry fields or repository surfaces, use the
   [package metadata guide](references/package-metadata.md).
4. Check every fact, number and claim against its source. Read
   [references/facts-and-adoption.md](references/facts-and-adoption.md) before writing an "at a glance" block or a download figure.
5. Where the page has structured data, check it against the visible page. Read
   [references/structured-data.md](references/structured-data.md) for the type each page gets and the privacy rules.
6. Build and run the site's own gates. On the docs site that is the SEO lint, the export-size
   check and the link check; for any built static site, run the bundled checker. Fix errors;
   report warnings as judgment calls.
7. Fix the owning source rather than annotating the draft. Report what changed, what was left
   alone and why, and any claim or remote setting you could not verify.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

## Capability catalog

Names and URLs in examples are illustrative unless the references list them as shared identifiers.

### Page signals

| Signal | What and when |
| --- | --- |
| Title | Distinguishing term first and product named; keep the rendered title unique and aim for at most 60 characters including the site suffix. |
| Blog `seoTitle` | When the visible title needs to stay longer, supply a search title of at most 60 characters in frontmatter; the site then appends ` \| Cratis Blog`. The heading, social title and JSON-LD headline keep `title`. |
| Description | Hand-written, one self-contained sentence that says what the page is or achieves; unique; at most 160 characters, 120-160 on the docs site. |
| Blog `excerpt` | Card text for listings; keep it different from `description`. |
| Lead passage | Where it helps, name the subject and answer the reader's question early; no fixed opener or length. |
| `<h1>` and headings | Exactly one `<h1>`; headings under about 70 characters; a question heading only when it is the reader's actual question. |
| `<html lang>` | Present on every indexable page. |
| Canonical | Absolute URL on the site's own host; docs use `https://www.cratis.io`, never the apex host. |
| Open Graph image | `og:image` with `og:image:alt`, width and height; 1200x630 for generated and share cards. A blog post without a cover gets a generated card; a cover is previewed at 1200x750 to keep its 16:10 shape. |
| Links to docs | Name the destination. In docs source, use relative file links within the owning product (sync rewrites them) and root-relative published routes across products; use absolute `https://www.cratis.io/...` links from off-site. |
| Image alt text | Describes the image; `alt=""` only for decoration. |
| Internal links | At least two inbound links and a link from the right hub; no orphan page. |
| `noindex` | Robots meta or `X-Robots-Tag` for pages that must stay out of search: member profiles, CV pages, thin tag pages, copied tool output. |
| Sitemap | Include indexable routes, not `noindex` pages or redirect stubs. Supply `<lastmod>` only when a real publication or modification date is available. |
| `robots.txt` | Present, declares the sitemap; change it only on purpose. |
| Redirect stubs and 404 | Stubs carry `noindex` and a canonical to the target, and stay out of the sitemap; unknown URLs return a real HTTP 404. |

### Content types

| Content type | What to check |
| --- | --- |
| Docs page | Hand-written description; the opening follows the page type; a scenario helps only where it fits. |
| Product index page | The product's purpose is clear near the beginning, without forcing a definition into the first sentence. |
| Reference page | Title is the exact name plus its product; tables, signatures and stable anchors; no pitch. |
| Blog post | Searchable topic title; conclusion in the first two sentences; named author, date, `lastUpdated` only for real changes; a link to the owning docs page. |
| Blog series | `series` with a title and an order (zero for the introduction); the series name never leads the post title. |
| Landing page | One primary term in the title, `<h1>` or first paragraph; a one-sentence definition above the fold; brand lines paired with a category term. |
| README | H1 may be "Cratis <Product>"; the first sentence defines it in 15-35 plain words; absolute links; a link to the product docs page. |
| Package metadata | Name the package's role and parent product in the description and README opener; direct readers to its docs. Use the fields and exact package identity for NuGet, npm, Maven Central, Hex or pkg.go.dev as applicable. |
| Repository and distribution surfaces | GitHub About, Docker Hub descriptions, analyzer help links, template messages and nested READMEs agree with the package definition and link to `https://www.cratis.io`. |
| Member profile and CV page | `noindex`, out of the sitemap, no `Person` or personal data in JSON-LD. |

### Docs-site generation

These are generated; check the rendered result and fix the generator, not the page.

| Generated output | What it does |
| --- | --- |
| Browser title | The page title plus the ` \| Cratis` suffix; generic, duplicate or language-variant titles gain the nearest meaningful parent, the section and the language in parentheses. |
| Hub titles | The home page and product hubs get a fixed descriptor title, "<Product>: <category>", kept in the site's metadata code; change it there. |
| Description fallback | Without frontmatter, a description is derived from the body, then a generic sentence; the lint still counts a page with neither as missing. |
| Social tags | `og:title`, `og:description`, `twitter:title` and `twitter:description` mirror the title and description. |
| JSON-LD page kind | Home: `Organization` and `WebSite`; product landing: `SoftwareApplication`; page with published children or a splash page: `CollectionPage`; glossary: `DefinedTermSet`; anything else: `TechArticle`. Every page but home adds a `BreadcrumbList`; 404 gets none. |
| Glossary terms | Each row of a two-column term and definition table on the glossary page becomes a `DefinedTerm`; a linked term points at its own page. |
| Dates | Use the page's actual last update for `dateModified`; postbuild adds sitemap `<lastmod>` only when it finds that date. |
| Copied pages | Embedded component-gallery pages are `noindex`; API reference pages get a canonical and a description. |

### Docs-site gates

| Gate | What it enforces |
| --- | --- |
| SEO lint | Warns on descriptions outside 120-160 characters or shared (errors only with `SEO_STRICT_DESCRIPTIONS=1`, unset in CI); fails pull requests whose duplicate browser titles within a section exceed the baseline; warns on missing descriptions above the baseline. Both baselines are 0. |
| Baseline update | Only to lower a baseline after a fix; never raise one to pass. |
| LLM export budgets | Every `llms-small.txt` at most 400,000 bytes and every `llms-full.txt` at most 19,000,000 bytes (each `llms-quick.txt` at most 15,000), site-wide and per product or family; pull requests fail above them. Trim curation and duplication, never raise a budget. |
| Link check | Internal links resolve after the build. |

### Structured data

| Capability | What and when |
| --- | --- |
| One `@graph` per page | Stable `@id`s; the organization is `https://cratis.no/#organization`. |
| Page types | Each page type gets one fitting type; see the table in the structured-data reference. |
| Visible facts only | Markup states only what the page shows; every date is real. |
| Forbidden types | No `HowTo`; no new `FAQPage` (keep an existing one with its visible answers). |
| People | Founder `Person` nodes only from approved public facts visible on the page; otherwise reference the organization by `@id`. Never community members. |
| Commercial data | No `offers`, prices, address or contact data without owner approval. |
| Validation | Validate with a schema.org or rich-results validator; invalid markup is worse than none. |

### Names and claims

| Capability | What and when |
| --- | --- |
| Organization and umbrella | "Cratis" for the organization, "Cratis Platform" for the umbrella; never "Cratis.io". |
| Product names | Full name on first mention ("Cratis Chronicle"), short name after; always the full form in package descriptions, README H1s and About text. |
| Offers | On the company site, present Build, Studio, Direct and Assurance before capability names; in technical copy and metadata, name the product. |
| Definition sentences and `sameAs` | Reuse the approved sentence and identifiers from the entities reference; never invent a name, URL or maturity word. |
| Claim gate | On the company site, follow its brand, messaging, site and page guides; they are not claim approval, so every material claim still needs its own evidence. |
| Fact block | One sourced "at a glance" block per entity page; every count has a source and an as-of month. |
| Download figures | Entry packages only, predecessors included, shared dependencies excluded, rounded down to a stated threshold. Downloads are never users or customers. |

### Built-site checkers

| Checker | What and when |
| --- | --- |
| Bundled checker | `node <skill-directory>/scripts/verify-discoverability.mjs --site <origin>` on a built static site before publishing. |
| `--site <origin>` | Required absolute HTTP(S) URL of the live site; its host is the expected canonical host. |
| `--root <dir>` | Readable directory to scan when the built site is not in `dist`, or is a plain-HTML repository root. |
| `--require-llms` | Where the site ships `llms.txt`, so a missing file is an error. |
| `--warn-only` | Report every finding as a warning, for a first pass on an unfixed site. |
| `--ignore <names>` | Comma-separated file or directory names to skip; replaces the built-in list. |
| Bundled checks | Errors: missing `<html lang>`, title, description or canonical; a relative canonical or one on another host; JSON-LD that does not parse or lacks a schema.org context; no `robots.txt`; no sitemap; an `llms.txt` without an H1 or links. Warnings: titles over 65 characters, descriptions outside 60-160, not exactly one `<h1>`, a JSON-LD node without `@type`, shared titles, no sitemap line in `robots.txt`, an `llms.txt` without a `>` summary. Skips `noindex` pages and redirect stubs. Exit 0 for warnings only or clean output, 1 for error findings, 2 for invalid `--site` or `--root`. |
| Shared CI workflow | `uses: Cratis/Workflows/.github/workflows/verify-discoverability.yml@main` to report findings in the job summary and annotations. It skips `noindex` pages and redirect stubs. |
| `site-path` | Required built site directory, relative to the repository root. |
| `base-url` | Required production origin for checking canonical and sitemap hosts. |
| `build-command` | Build the site in the job only if not prebuilt or plain HTML. |
| `ignore` | Skip files or directories by site-relative globs, separated by commas or newlines. |
| `node-version` | Select a Node runtime when the site's build requires a specific one. |
| `runs-on` | Select a runner; for private repositories, use the project's self-hosted scale-set label. |
| `fail-on: error` | Make the shared workflow fail on error-level findings once the site is clean; otherwise it only reports findings. |
| Shared checks | Errors: unreadable files or directories, missing `<html lang>`, missing, empty or multiple titles, missing, non-absolute or off-host canonical, unparseable JSON-LD, missing `robots.txt` or its `Sitemap:` line, missing sitemap or sitemap entries with invalid URLs, a different host or no matching built file. Warnings: titles over 60 characters, missing or over-160 descriptions, `og:image` missing or without `og:image:alt`, no `llms.txt`. |

The checkers do not run the docs site's SEO lint or export budgets; run those gates too.

## Pitfalls

- A description that repeats the title or a sibling page's description.
- Raising a lint baseline or export budget instead of fixing the page.
- Padding to a word count; a complete page is done.
- Keyword repetition or text hidden from readers to target crawlers.
- Apex `https://cratis.io/` links; the docs host is `https://www.cratis.io`.
- A README edit taken as proof that a registry, GitHub or Docker Hub setting changed.
- Download counts written as users, customers or installations.
