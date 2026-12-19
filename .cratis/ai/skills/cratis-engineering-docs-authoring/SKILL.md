---
name: cratis-engineering-docs-authoring
description: Use when drafting or revising one Cratis documentation page (tutorial, how-to, explanation or reference) in a product, client or backend repository's Documentation folder, on the documentation site or in Cratis AI, once its reader, owning page and product evidence are known. Not for planning a reader journey or choosing presentation components (use cratis-documentation-writing), and not for proving sample code correct (use cratis-technical-examples).
license: LICENSE
metadata:
  cratis-hint-paths: "**/{Documentation}/**/*.{md,mdx}"
---
<!-- cratis-ai-managed: skills/cratis-engineering-docs-authoring/SKILL.md -->

# Cratis documentation authoring

## Contents

- What this skill owns
- Where a page lives
- How a source page reaches the site
- Default path
- Choose the document type
- Draft the explanation
- Capability catalog
- Correctness boundary
- Output

## What this skill owns

Draft one accurate page in its owning source: content, frontmatter, asides, code,
links and the page's own navigation entry. Neighbors own the rest:

- `cratis-documentation-writing`: reader journey, series design, which teaching
  component fits, and the fresh-context reader review.
- `cratis-technical-examples`: correctness of samples and snippets against
  released source.
- The `editing-cratis-docs` and `documentation-structure-and-formatting` rules
  (loaded for Markdown in a `Documentation` folder): ownership lookup, redirects, preview
  and publication tracing.

Before drafting, identify the owner, destination, document type, reader outcome
and released evidence for each claim. Ask only when materially different
readers, outcomes or product choices remain plausible.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.
This skill has no SDK-specific references; use `cratis-technical-examples` for SDK examples.

## Where a page lives

| Page | Author it in | Reaches readers as |
| --- | --- | --- |
| Product page: Chronicle, Arc, CLI, Components, Fundamentals, Identity, AuthProxy, Screenplay, Stage, Showrunner, Templates, Prologue, Choreography, Chronicle MCP, Architecture | the product repository's `Documentation` folder | synced to `/<product>/`, such as `/chronicle/` or `/components/` |
| Chronicle .NET client page | `clients/dotnet/` in Chronicle's `Documentation` folder | `/chronicle/clients/dotnet/` |
| Chronicle Kotlin/Java, TypeScript or Elixir client page | that client repository's `Documentation` folder | `/chronicle/clients/<client>/` |
| Arc C# backend page | `backend/csharp/` in Arc's `Documentation` folder | `/arc/backend/csharp/` |
| Arc Kotlin/Java, TypeScript or Elixir backend page | that backend repository's `Documentation` folder | `/arc/backend/<backend>/` |
| Go client, backend or Fundamentals page | that Go repository's `Documentation` folder | `/chronicle/go/`, `/arc/go/`, `/fundamentals/go/` |
| Organization contributing guide | the organization's `.github` repository | `/contributing/` |
| One client's code inside a shared page | that client repository's snippet root | a tab in the shared page |
| Cross-product page, the AI topic, glossary | the site repository's `web/src/content/docs/` | as authored |
| Cratis AI repository documentation | the AI repository's `Documentation` folder | GitHub only; the site does not sync it |

Never edit the synchronized copy inside the site repository; the next sync
overwrites it. Edit the source the table names.

## How a source page reaches the site

The site's sync converts each product page before the Starlight build:

- Sync copies `title`, `description`, `sidebar` and `tableOfContents`, and
  generates edit and update metadata. The title falls back to the first H1 or
  the file name; sync removes the leading H1 and derives missing descriptions.
- DocFX constructs are translated: alerts become asides, `[!INCLUDE]` is
  inlined, and `xref:` links shrink to their text.
- Inline relative page links and literal `href` attributes become site routes;
  links leaving the documentation root can become source-repository links.
  Reference-style definitions are not rewritten.
- `<ChronicleClientTabs>` and `<ArcBackendTabs>` expand into synchronized
  language tabs for the available snippets, with source links when resolved.
- `toc.yml` files become the product sidebar. Top-level sections are grouped
  into the site's sidebar buckets by exact section name.
- `mermaid` and `eventmodeling` fences prerender to SVG when possible and fall
  back to client rendering when prerendering fails.
- Nothing under `_includes`, `_shared`, `_snippets`, a snippet root or a
  private folder (`.ai-work`, `.agents`, `.ai`, `.claude`, `.git`, `.github`,
  `.pi`, `.vscode`) becomes a page, and links into private folders fail the
  sync.

The site's Markdown export keeps prose, fences and tables but not every
component, so information a component carries must also survive as text.

## Default path

Names in the examples are illustrative. Read the closest page in the owner's
section before creating a file. Choose the publication path first:

- **Synced product page (default):** follow the steps below.
- **Site-owned page:** write directly in the site's Starlight collection. Use
  Starlight frontmatter and add any new nav entry to the site's sidebar, not a
  product `toc.yml`. Run the site check and verify changed snippets separately.
- **GitHub-only Cratis AI page:** match adjacent Markdown pages (often H1-first),
  use relative file links and run markdownlint with the owner's configuration.
  No product frontmatter or `toc.yml` required; use prose or blockquotes, not
  Starlight directives or MDX.

For synced product pages:

1. Create a lowercase, hyphenated `.md` page in the owning `Documentation`
   section. Add `title` and a unique 120–160 character `description`; start
   body sections at H2, without a body H1.
2. Draft for one document type and develop the explanation from a concrete
   example. Fence code with its language. On shared Chronicle or Arc pages,
   use `.mdx` and the tab macro for SDK examples; put snippets in the SDK repos.
3. Place the appropriate aside before the risky step. Use inline links to
   actual `.md`/`.mdx` files within the product and published routes across
   products. Add a new page to the section's `toc.yml`; confirm the entry resolves.
4. Run the owner's documentation gate and the site check for rendering or
   cross-product links. For any changed snippet, require the owning SDK's
   validator to pass. Chronicle's Markdown gate does not compile snippets;
   Arc's does for C#. Check the site audit for blocked validators or run
   `npm run variant-docs:check:ci` in `web/`. Report missing or blocked checks.

Read [site format](references/site-format.md) for syntax, snippet locations,
component props and gate commands.

## Choose the document type

Use Diátaxis to give the page one main job. Include the brief context that makes
the task work; link out instead of embedding another page's lesson or lookup.

| Type | Reader need | Shape |
| --- | --- | --- |
| Tutorial | Learn by completing a guided outcome | Ordered steps with visible results |
| How-to | Solve one concrete problem | Prerequisites, direct procedure, necessary concepts and effects beside the step, completion check |
| Explanation | Understand why and when | Concepts, boundaries, trade-offs; useful diagrams or short examples, not a full procedure |
| Reference | Look up exact information | Exhaustive tables, fields, commands, signatures; short explanation where a default or interaction needs it |

## Draft the explanation

1. Open where the reader's task starts. A tutorial can introduce a concrete
   problem and the capability that helps; a lookup can state its contract.
2. Organize by the reader's workflow, not by namespaces or an alphabetical API
   dump.
3. Use active voice, present tense and American English. Address the reader for
   actions; make the component or API the subject when explaining its contract.
4. Develop the explanation from the concrete example. Establish what changes
   and why it matters, then build toward the next action. Check ownership, host
   boundaries, connecting identifiers, defaults, observable results and
   failure or recovery behavior; weave the answers in where they help, not as a
   paragraph template. Read [explaining-code.md](references/explaining-code.md)
   when teaching a code example or deciding whether clients share a section.
5. Take code from `cratis-technical-examples`: verify every API and command
   against released first-party source, and never translate one client's
   example into another language by guess.
6. State maturity, authorization, side effects, unsupported surfaces or a
   simpler alternative when they change the reader's choice. Keep a warning
   before the risky action and a limit beside the behavior it qualifies.
7. Show a visible result in tutorials and procedures. Use a diagram for a
   non-trivial relationship, not on every page.
8. Reread the page as connected prose and repair missing connections rather
   than adding stock labels. Keep shared concepts separate from client
   behavior: matching code shape proves no parity. Link the next page when the
   reader has a useful next step.

## Capability catalog

The Cratis publication mechanisms below apply to synced pages unless noted.

### Page files and frontmatter

- `.md`: the default for every page, including asides, tables and diagrams.
- `.mdx`: only when the page imports a component or uses a tab macro; the
  authoring checks reject imports and components in `.md`.
- `title`: rendered H1; keep it unique within its top-level site section to avoid duplicate browser titles.
- `description`: 120–160 characters and unique across the site; the SEO check
  flags other lengths and shared descriptions, and the site uses it for search
  results and link cards.
- `sidebar`: carried through sync (Starlight `label`, `order`, `badge`); product
  navigation order and labels still come from `toc.yml`.
- `tableOfContents`: carried through; `false` hides the on-page outline when the
  page has no useful sections.
- `sharedTopicBridge: true`: marks a client or backend repository page that
  covers only that client's specifics for a topic the shared docs own and links
  to the shared page; the site's variant check then does not count it as a
  duplicate topic page.
- Other keys such as `uid` or `applyTo`: dropped by sync; never rely on them.
- `template`: site-owned pages only; select the splash layout for a landing.
- `hero`: site-owned pages only; configure a landing hero.
- `head`: site-owned pages only; add page-specific metadata.
- `slug`: site-owned pages only; override the file-derived route when needed.
- `editUrl`: disable the edit link on a site-owned page when needed; sync generates this key for product pages.
- Folder landing: use `<folder>/index.md[x]` or a sibling `<folder>.md[x]`, not both. Only a sibling `<folder>.md` triggers sync's `overview` rename.

### Headings and prose

- H2 for the page's main sections, H3 below; sentence case; no terminal
  punctuation (site lint warns).
- Repeat a heading only under different parents; markdownlint rejects sibling
  duplicates.
- Descriptive link text; "here", "click here", "link" and "see documentation"
  fail the site lint.
- `TODO`, `FIXME`, `TBD` and placeholder text fail the site lint.
- "simply", "just", "obviously", "easily", "of course", "clearly" and
  "trivially" draw site-lint warnings; cut them.

### Asides and alerts

Open a callout with one of these types and optional `[Title]`; close it with `:::`.

- `:::note`: a boundary or condition that changes interpretation.
- `:::tip`: an optional improvement.
- `:::caution`: a risk the reader should understand before acting.
- `:::danger`: irreversible or security-relevant consequences.
- DocFX alerts (`> [!NOTE]`, `TIP`, `IMPORTANT`, `WARNING`, `CAUTION`): converted
  on sync, with `IMPORTANT` → note, `WARNING` → caution and `CAUTION` → danger;
  keep them only where a product page already uses them. Site-authored pages
  fail the lint with them.
- `<Aside>` component: MDX only; use it inside another component where a `:::`
  directive cannot go.

### Code and diagrams

- Language-tagged fence: always; add `title="<file path>"` when the reader needs
  to know which file the code belongs to.
- `screenplay`, `pdl`, `pql`, `ebnf`, `flow` and `gitignore` fences render as
  plain text; `env` highlights as INI.
- `mermaid` fence: sequence, state or architecture relationships.
- `eventmodeling` fence, or a `mermaid` fence whose first line is
  `eventmodeling`: an event-model timeline of screens, commands, events and read
  models.
- GitHub-flavored table with a separator row: comparisons and reference
  lookups.
- Image beside the page (`.png`, `.jpg`, `.jpeg`, `.gif`, `.svg`, `.webp`,
  `.avif` are copied with it), with alt text that states what it shows.

### Multi-language examples

- `<ChronicleClientTabs snippet="<id>" />`: client code on a Chronicle shared
  page (any page outside `clients/` and `client-snippets/`); tabs C#, Kotlin,
  Java, Elixir, TypeScript for each client that has the snippet.
- `<ArcBackendTabs snippet="<id>" />`: backend code on an Arc shared page; tabs
  C#, Java, Kotlin, TypeScript.
- `variants="<key>,<key>"`: restrict tabs to SDKs the example applies to; use keys for that macro (see Tab macros and snippets). Unknown keys fail expansion.
- `syncKey="<key>"`: put the tabs in a different tab-sync group; rarely needed.
- Macro placement: one self-closing tag alone on a top-level line in `.mdx`; only literal string attributes, no expressions, spreads or nesting.
- Snippet file `<snippet root>/<id>.md` in each client repository: fenced code and client notes; if both extensions exist for an ID, `.mdx` wins.
- Unreferenced Chronicle snippet: fails the authoring check; delete it or
  reference it.
- Client without a shared capability: use a `text` snippet naming the gap and alternative, not shared prose (Chronicle checks this). Use `variants` if the concept itself is SDK-specific.
- A snippet root's `legacy/` folder: never add to it; the site's variant check
  fails when it grows.
- Direct client-language fence on a shared page: fails Chronicle's authoring
  check; on Arc and site pages the site's variant audit fails any increase.
- New page in a client repository for a topic the shared docs own: the site's
  variant audit fails the growth; add a snippet to the shared page instead, or
  write a `sharedTopicBridge` page when the client needs its own explanation.
- SDK with no macro variant: keep its examples in its own documentation.

### Links, includes and assets

- Inline relative link with the real extension (`../events/appending.mdx` in Chronicle): within a product; directories take a trailing slash.
- Root-relative route (`/cli/getting-started/`): another product or a
  site-authored page; never an absolute site URL or a GitHub source link.
- Reference-style link definitions: use published routes, not source-relative destinations, because sync leaves definitions untouched.
- `[!INCLUDE [label](<path>)]`: reuse a Markdown fragment kept under
  `_includes`, `_shared` or `_snippets`; site-authored pages cannot use it.
- `xref:` links: never; name the API in inline code and link the page that documents it.
- `.html`, `.js`, `.css`, `.json`, `.play`: publishable demos, supporting files and downloads; inline links to in-root files are rewritten to their published paths.

### Navigation

- `toc.yml` entry `name` + `href`: add a new page in its section; the `href`
  must resolve to an existing file without `..`, and every Chronicle page must
  be referenced exactly once.
- `href: <folder>/toc.yml`: nest a sub-folder's own `toc.yml`; never with
  `items`.
- `items`: an inline group; keep `href` off the group entry (Chronicle rejects
  the combination) and list the landing page as its first item.
- External URLs and `/api/` routes in `toc.yml`: left out of the sidebar.
- New or renamed top-level section: the site buckets sidebars by exact section
  name, so the site repository's bucket list needs the same change.

### Teaching components

Choose them with `cratis-documentation-writing`; all need `.mdx`, and each
product's markdownlint configuration lists the components it allows.

- `Aside`: callout nested inside a component.
- `Badge`: short status label.
- `Card`: highlight a topic or feature.
- `CardGrid`: group related cards.
- `Code`: render a code string when a fence cannot be used.
- `FileTree`: show the files a task creates or edits.
- `Icon`: supply a visual cue beside a label.
- `LinkButton`: highlight a primary next action.
- `LinkCard`: link to the next page with context.
- `Steps`: render an ordered procedure.
- `Tabs`: group interchangeable alternatives authored on the page.
- `TabItem`: label and hold one alternative inside `Tabs`.
- `TopicHero`: introduce a section landing.
- `YouWillLearn`: preview tutorial outcomes.
- `Recap`: summarize a tutorial chapter.
- `SimpleCard`: offer a compact icon link.
- `FullStackTabs`: pair a backend producer (`csharp` slot) with its frontend consumer (`typescript` slot), not alternative SDKs.
- `FullStackTabs.csharpLabel`: override the backend tab label; keep it consistent within a sync group.
- `FullStackTabs.tsLabel`: override the frontend tab label; keep it consistent within a sync group.
- `FullStackTabs.syncKey`: use a different group when its selection must be independent.
- `OsAwareTabs`: present per-OS install or shell steps.
- `StorybookEmbed`: embed a live component story.
- `StackDiagram`: show the Cratis Stack layers with an optional product highlight.

See Teaching components in [site format](references/site-format.md) for component props.

### Gates

- `verify-markdown.sh` in the owner's `Documentation` folder: run with Bash from the repository root where present; otherwise follow its markdownlint configuration.
- SDK snippet validator: require a pass for changed snippets; use the owner's validator even if its page gate passed.
- `npm run check` in `web/`: sync, build, variants, docs lint, SEO, links, prose, markdownlint and external links; inspect skipped checkouts and blocked validators.
- `npm run variant-docs:check:ci` in `web/`: run the variant audit with blocked configured validators treated as failures.
- `CRATIS_REPOS_ROOT`: point site checks at a non-default location for product checkouts.

## Correctness boundary

Never invent product APIs, customer claims, versions, support commitments,
marketplace availability or private implementation details, and never copy a
code sample from memory. If released source cannot prove a claim, omit it or
mark the gap for the owning maintainer. Keep real project paths, credentials,
local endpoints and private data out of shared examples and assets. Folder
exclusions do not protect text pasted into a published page.

A successful build proves rendering, not technical correctness. The owning
repository still runs its documentation, snippet, link and product gates. For a
new or materially changed journey, use the fresh-context reader review in
`cratis-documentation-writing`; report it when unavailable, because source
checks and a build do not prove comprehension.

## Output

Deliver the page at its owning destination and any changed snippets in their
owning repositories. For a new synced page, include its `toc.yml` entry; for a
site-owned page, update the Starlight sidebar only if needed. Leave generated
copies, broader navigation and unrelated files alone. Report evidence checked
and outstanding gates.
