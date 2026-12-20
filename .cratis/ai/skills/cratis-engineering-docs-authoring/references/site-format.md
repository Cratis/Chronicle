<!-- cratis-ai-managed: skills/cratis-engineering-docs-authoring/references/site-format.md -->
# Cratis documentation site format

## Contents

- Page skeleton
- Frontmatter
- Asides
- Code fences and diagrams
- Tab macros and snippets
- Links and includes
- toc.yml
- Teaching components
- Site-authored pages
- Repository-local documentation
- Gates
- A page exists but its sidebar entry is missing

Follow the owning repository's stricter format where it has one.

## Page skeleton

A shared Chronicle page that shows client code, saved as `reserve-stock.mdx`:

```markdown
---
title: Reserve stock when an order is placed
description: Reserve stock with a StockReserved event when an order is placed, then read the reservation back from a projection so the warehouse screen shows it.
---

An order can only ship when its items are reserved. Append the reservation when
the order is placed, so every later decision sees it.

## Append the reservation

<ChronicleClientTabs snippet="orders/reserve-stock" />

:::caution[Reservations stay until you release them]
Cancelling an order does not remove its reservation. Append a release event
when the order is cancelled.
:::

## Next steps

Read the reservation back with a [projection](../projections/index.md).
```

Without a tab macro or component, the same page is `.md`.

## Frontmatter

| Key | Product page | Site-authored page | Notes |
| --- | --- | --- | --- |
| `title` | yes | yes | Unique within its top-level site section; only sync falls back to the first H1 or file name |
| `description` | yes | yes | 120–160 characters, unique across the site; sync derives a description when absent |
| `sidebar` | copied | yes | Starlight `label`, `order`, `badge`; product order and labels come from `toc.yml` |
| `tableOfContents` | copied | yes | `false` hides the on-page outline |
| `template` | dropped | yes | Choose `splash` for a landing that uses the splash layout |
| `hero` | dropped | yes | Add a landing hero |
| `head` | dropped | yes | Add page-specific metadata |
| `slug` | dropped | yes | Override the file-derived route when the page needs a different public path |
| `editUrl` | generated | yes | Set `false` for a site-owned page that should not offer an edit link |
| `sharedTopicBridge` | client or backend repository only | no | `true` exempts a client-specific page on a shared topic from the variant check; dropped by sync |
| Other product keys such as `uid` and `applyTo` | dropped | omit | Do not carry DocFX metadata into Starlight |

Sync generates `editUrl` and sets the last-updated date when it can resolve it
from the source repository.

## Asides

```markdown
:::note[What the setting controls]
Body text, lists and code fences are allowed inside.
:::
```

Variants are `note`, `tip`, `caution` and `danger`; the `[Title]` is optional.
Use `caution` for a step that can lose data or surprise the reader and `danger`
for an irreversible or security-relevant action.

Existing product pages may use DocFX alerts; sync maps them:

| Alert | Aside |
| --- | --- |
| `> [!NOTE]`, `> [!IMPORTANT]` | `note` |
| `> [!TIP]` | `tip` |
| `> [!WARNING]` | `caution` |
| `> [!CAUTION]` | `danger` |

The alert marker must stand alone on its line with the body on following `>`
lines. Write new callouts as `:::` asides; site-authored pages fail the lint
with an alert.

## Code fences and diagrams

- Tag every fence with its language. Add `title="<path/to/file>"` metadata
  when the reader must know which file the code belongs to.
- Dedent extracted snippets to their natural indentation and say what setup is
  omitted rather than implying an excerpt runs on its own.
- `screenplay`, `pdl`, `pql`, `ebnf`, `flow` and `gitignore` render as plain
  text; `env` highlights as INI.
- A `mermaid` fence prerenders to SVG when possible; a failed prerender falls
  back to client-side Mermaid rendering.
- An event-model timeline uses an `eventmodeling` fence or a `mermaid` fence
  starting with `eventmodeling`. For client rendering, the site converts a
  non-prerendered `eventmodeling` fence to the Mermaid form. Check the rendered
  diagram rather than treating a successful build as proof it renders.

## Tab macros and snippets

```markdown
<ChronicleClientTabs snippet="orders/reserve-stock" />
<ArcBackendTabs snippet="orders/place-order" variants="csharp,typescript" />
```

Each snippet root is a folder inside the named repository's `Documentation` folder.

| Macro | Tab group | Variant key: tab, repository and snippet root |
| --- | --- | --- |
| `ChronicleClientTabs` | `chronicle-client` | `csharp`: C#, Chronicle `client-snippets/`; `kotlin`: Kotlin, Chronicle.Kotlin `client-snippets/`; `java`: Java, Chronicle.Kotlin `client-snippets-java/`; `elixir`: Elixir, Chronicle.Elixir `client-snippets/`; `typescript`: TypeScript, Chronicle.TypeScript `client-snippets/` |
| `ArcBackendTabs` | `arc-backend-language` | `csharp`: C#, Arc `client-snippets/`; `java`: Java, Arc.Kotlin `client-snippets-java/`; `kotlin`: Kotlin, Arc.Kotlin `client-snippets/`; `typescript`: TypeScript, Arc.TypeScript `client-snippets/` |

- `snippet` (required): a relative ID without extension. No leading slash,
  backslash, empty segment, `.` or `..` segment. `.md` is sufficient for fences
  and prose; if both `<root>/<id>.mdx` and `<root>/<id>.md` exist, `.mdx` wins.
- `variants`: comma-separated keys from the macro's row; restrict the tabs only
  when the example applies to those clients alone. Unknown keys fail expansion.
- `syncKey`: a different tab-sync group; keep the default unless two tab sets
  must switch independently. Tab selection syncs by label within a group.
- In `.mdx`, put one self-closing macro alone on a top-level line, not inside
  a list, blockquote or component. Use quoted literal strings for `snippet`,
  `variants` and `syncKey`, not expressions or spread attributes. Do not import
  the macro: the pipeline expands product pages at sync and site pages at build.
- Tabs appear in the table's order for clients with the file. A missing variant
  emits a warning and has no tab; no matches fail expansion.
- A snippet holds fenced code and client-specific notes. The pipeline strips
  frontmatter and leading HTML comments and does not publish the snippet root
  as pages. Keep real project paths, credentials, local endpoints and private
  data out of snippets, pages and assets; folder exclusions do not redact text.
- When a client lacks a shared workflow, give it a snippet that says so and
  names the alternative, rather than writing the absence into shared prose:

  ````markdown
  ```text
  This SDK does not support this workflow. Use an SDK that supports it.
  ```
  ````

- Never add files under a snippet root's `legacy/` folder; the variant check
  fails when its count grows.
- A client repository page on a topic the shared docs own counts as a
  duplicate unless its frontmatter has `sharedTopicBridge: true`. Keep such a
  page to that client's specifics and link the shared page for the concept.
- Go clients and backends have no variant in either macro, and the Elixir Arc
  backend has no snippet root; their pages carry their own code.

## Links and includes

- Within a product: prefer an inline link to the actual file, such as
  `../events/appending.mdx` on a Chronicle page one folder deep, or a directory
  path with a trailing slash. Sync rewrites inline destinations and literal
  `href` attributes to routes.
- Across products or to a site-authored page: a published root-relative route
  such as `/cli/getting-started/`. Never an absolute site URL or a GitHub source link.
- A relative link that leaves the product's documentation root can become a
  source-repository link; use a published route when the target is a page.
- Link definitions are not rewritten. If using a reference-style definition,
  keep it on the same page and use the published route, not a source-relative path.
- `[!INCLUDE [shared prerequisites](_includes/prerequisites.md)]` inlines a
  fragment. Keep fragments under `_includes`, `_shared` or `_snippets` so they do
  not become pages.
- Never use `xref:`; sync reduces it to plain text. Name the API in inline code
  and link the page that documents it.
- Images (`.png`, `.jpg`, `.jpeg`, `.gif`, `.svg`, `.webp`, `.avif`) can sit
  beside the product page. Use meaningful alt text; Astro handles image paths.
- Public demos and downloads (`.html`, `.js`, `.css`, `.json`, `.play`) are also
  copied and published. Link to an in-root asset inline; sync rewrites it to
  the product's published asset path. Include only files intended to be public.

## toc.yml

```yaml
- name: Overview
  href: index.md
- name: Reserve stock
  href: reserve-stock.mdx
- name: Projections
  href: projections/toc.yml
- name: Recipes
  items:
    - name: Overview
      href: recipes/index.md
    - name: Release a reservation
      href: recipes/release-reservation.md
```

- `name` is the sidebar label; `href` is relative to the `toc.yml` folder and
  must resolve to an existing file. Chronicle rejects `..` in an `href`; link
  the section landing instead.
- `href: <folder>/toc.yml` nests that folder's own `toc.yml` as a collapsed
  group; a nested toc with a single page collapses to that page. Never add
  `items` to it.
- `items` builds an inline collapsed group. Keep `href` off the group entry;
  Chronicle's authoring check rejects the combination.
- External URLs and `/api/` routes are left out of the sidebar.
- Give a folder one landing. A sibling `<folder>.md` causes sync to rename
  `<folder>/index.md` or `index.mdx` to `overview` with the same extension.
  A sibling `<folder>.mdx` does not trigger that fallback; avoid both collisions.
- Chronicle fails a page referenced by no `toc.yml` and a page referenced
  twice.
- A top-level `Overview` entry stays first; other top-level names are matched
  exactly against the site's sidebar buckets, and an unclaimed name lands
  ungrouped at the end.

## Teaching components

Import Starlight components from `@astrojs/starlight/components` and site
components from `@components/<Name>.astro`. Pick them with
`cratis-documentation-writing`, and confirm the component is in the owning
repository's markdownlint allow list.

| Component | Props and slots | Use for |
| --- | --- | --- |
| `Aside` | `type`, `title` | A callout inside another component |
| `Steps` | an ordered list as children | A numbered procedure |
| `Tabs`, `TabItem` | `TabItem` takes `label`; `Tabs` takes `syncKey` | Interchangeable alternatives written on the page |
| `Card`, `CardGrid`, `LinkCard` | `LinkCard` takes `title`, `href`, `description` | Landing and next-step navigation |
| `Badge`, `Icon`, `LinkButton`, `FileTree`, `Code` | Starlight's documented props | Status labels, icons, call-to-action links, folder layouts, generated code |
| `TopicHero` | `title` (required), `icon`, `eyebrow`; body slot | A section landing's hero |
| `YouWillLearn` | optional `title`; a list in the body | A tutorial's outcomes |
| `Recap` | optional `title`; body slot | Closing a tutorial chapter |
| `SimpleCard` | `title`, `icon`, `link` (all required); body slot | A compact icon card that links on |
| `FullStackTabs` | named slots `csharp` and `typescript`; optional `csharpLabel`, `tsLabel` and `syncKey` | A backend producer and its frontend consumer; override labels only when needed and use a different sync key for independent selection |
| `OsAwareTabs` | named slots `linux`, `macos`, `windows`; optional `syncKey` | Per-OS install or shell steps |
| `StorybookEmbed` | `storybook` (site-root path), `path` (story deep link), `height`, `title`, `fullPage` | A live component story |
| `StackDiagram` | optional `current` (a product key such as `arc`) | The layered Cratis Stack, linking each product |

The site repository's other components (`StackJourney`, `UpgradePath`,
`SampleRoster`, `SamplesHero`, `Pulse`, `LastReleased`, `RotatingHero` and the
page-frame overrides) serve specific site pages; do not use them in authored
pages.

## Site-authored pages

Author these directly in the Starlight collection. Set `title` and `description`
in frontmatter and link to published routes: this page does not go through
product sync. Add a sidebar entry in the site's Starlight navigation when the
page belongs there, not in a product `toc.yml`. Use this path for cross-product
and site-owned topics, never for a synchronized copy.

## Repository-local documentation

Cratis AI's `Documentation` folder is read on GitHub. Match adjacent Markdown
pages and use relative file links. An H1-first page does not need product
frontmatter or a `toc.yml` entry. Use prose or blockquotes instead of Starlight
asides, MDX components or macros. Follow the repository's markdownlint rules.

## Gates

Run from the owning repository root unless noted. For each script below, pass
its path in the owning product or SDK's `Documentation` folder to the named
interpreter. Require the owning SDK's validator to pass for changed snippets,
not just the Markdown or site gate. Report missing tools and skips.

| Repository | Gate | Checks |
| --- | --- | --- |
| Chronicle | `verify-markdown.sh` with Bash | markdownlint and authoring (asides, MDX, macros, landings, `toc.yml`, client fences, unused snippets and capability claims); no snippet compilation |
| Arc | `verify-markdown.sh` with Bash | markdownlint, authoring, links and C# snippet compilation |
| CLI, Components, Fundamentals, Choreography | `verify-markdown.sh` with Bash | markdownlint and that repository's link or authoring checks |
| SDKs providing either macro's snippets | `validate-client-snippets.py` with `python3` | run in each changed snippet's owner; the JVM validator covers both Kotlin and Java |
| Site | `npm run check` in `web/` | sync, build, variant audit, docs lint, SEO, links, prose, markdownlint, external links |
| Site | `npm run variant-docs:check:ci` in `web/` | variant audit; a blocked configured validator fails this run |

`npm run check` can exit zero with blocked validators. Read its result for
blocked validators and missing checkouts, or use the strict variant command.
Neither proves validation for SDKs without a configured check. Run the owning
validator directly if coverage is unclear: for example, Arc's JVM compilation
validator covers both Kotlin and Java snippets, while its documentation source
check does not compile them. Set `CRATIS_REPOS_ROOT` if the site's product
checkouts are not in the default locations.

The variant audit also checks for increases in direct SDK fences on shared
pages, legacy snippets and duplicate shared-topic pages.

## A page exists but its sidebar entry is missing

- Compare the generated slug with the link or entry: punctuation in a name is
  dropped (`react.mvvm` becomes `reactmvvm`), so a hand-written target with the
  dot is broken.
- External links and `/api/` routes are omitted by design. A `../` target
  (where the owning repository allows it) resolves within its own product and
  is counted broken when the slug is missing; tell a broken entry from an
  intended omission.
- A nested `toc.yml` with one page collapses into that page rather than show a
  group.
- A stale preview can hide a fix; restart it before concluding the entry is
  still missing.
