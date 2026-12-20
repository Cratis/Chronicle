<!-- cratis-ai-managed: skills/cratis-documentation-writing/references/cratis-site.md -->
# Cratis site specifics

## Contents

- Teaching components
- Product includes and variant tabs
- Upgrade picker
- Preserve the text and citation path
- Maturity
- Cross-product compatibility
- Prompter as a documentation signal
- Bridges and comparisons
- Structure and publishing
- Site and series architecture

## Teaching components

Default to Markdown with native `note`, `tip`, `caution` and `danger` aside directives and language-tagged fences. Use `.mdx` for component imports and JSX only where the owning pipeline supports them. Choose a component only when it helps the reader act, understand or recover. For Markdown children, retain blank lines and semantic heading/list order. Check keyboard navigation, focus, text alternatives and presentation on small screens and in both themes when relevant.

### Starlight

Import named components from `@astrojs/starlight/components`. Props are optional unless marked required; omit defaults in examples.

| Component | Options and content |
| --- | --- |
| `Aside` | Body holds the callout. `type` selects `note`, `tip`, `caution` or `danger`; `title` overrides the type heading; `icon` overrides its icon when useful. |
| `Badge` | `text` (required) states the status; `variant` sets its emphasis (`default`, `note`, `tip`, `caution`, `danger`, `success`); `size` adjusts prominence (`small`, `medium`, `large`); `class` and other span attributes style or annotate the label. |
| `Card` | `title` (required) names the choice; `icon` adds a visual cue; body describes it. |
| `CardGrid` | Body contains peer cards; `stagger` offsets alternating cards when that layout fits. |
| `LinkCard` | `title` (required) names the destination; set `href` to its URL; `description` tells the reader why to visit; other anchor attributes apply to the link. |
| `LinkButton` | `href` (required) goes to the destination; body is the action label; `variant` sets prominence (`primary`, `secondary`, `minimal`); `icon` adds a cue; `iconPlacement` places it at `start` or `end`; other anchor attributes apply to the link. |
| `Icon` | `name` (required) selects a Starlight icon; `label` names a meaningful icon for assistive technology (otherwise hidden); `color` and `size` adjust appearance; `class` applies custom styling. |
| `Steps` | No props. Use one ordered list; its start number can continue a sequence. Keep tabs outside `Steps`; use numbered H2s for a tabbed procedure. |
| `FileTree` | No props. Use a nested unordered list; a nested list or trailing `/` denotes a directory, bold highlights a path, trailing text explains an entry, and `…` indicates omitted entries. |
| `Tabs` | Body holds `TabItem`s. `syncKey` shares a recurring choice by matching tab label across groups and visits in the reader's browser. Use distinct keys for unrelated choices. |
| `TabItem` | `label` (required) identifies an alternative and is the matching key for synced tabs; `icon` adds a visual cue; body gives the alternative's self-contained instructions. |
| `Code` | `code` (required, nonempty string) is the payload; no child content. Use only when a fenced block cannot carry the code. Options below. |

`Code` options beyond the payload (a normal fence remains the default):

- `lang`: select syntax highlighting for the code's language.
- `meta`: pass fence metadata when the renderer needs annotations or display options.
- `locale`: override localized renderer labels for the block.
- `class`: style the outer code group when the page needs a custom layout.
- `wrap`: wrap long lines on narrow screens without changing copied code.
- `preserveIndent`: choose whether wrapped lines retain their source indentation.
- `hangingIndent`: add columns of indentation to wrapped lines.
- `title`: show a filename in a code frame or a title in a terminal frame.
- `frame`: override automatic framing with `code`, `terminal` or `none`; `auto` leaves detection in charge.
- `mark`: highlight neutral lines, ranges or text to guide attention.
- `ins`: highlight lines, ranges or text as inserted.
- `del`: highlight lines, ranges or text as removed.
- `useDiffSyntax`: interpret leading `+` and `-` as diff markers even outside the diff language.

### Cratis site components

For site-owned MDX, import a component by name from `@components/<Component>.astro`. Do not assume the same import works in another publishing pipeline.

| Component | Options and content |
| --- | --- |
| `YouWillLearn` | Body lists outcomes; override `title` only when the chapter needs a different heading. |
| `Recap` | Body summarizes outcomes and can link the next chapter; override `title` only when a different heading helps. |
| `TopicHero` | `title` (required) names the topic; `eyebrow` adds orientation above it; `icon` visually identifies it; body introduces the section. |
| `SimpleCard` | `title`, `icon` and `link` (all required) label, identify and route the feature card; body explains the destination. |
| `FullStackTabs` | Name corresponding examples in the `csharp` and `typescript` slots; `csharpLabel` and `tsLabel` override role labels; `syncKey` scopes the persisted choice. These roles are not alternatives to required actions: keep the actions sequential. |
| `OsAwareTabs` | Fill `macos`, `linux` and `windows` slots with complete OS instructions or explicit support boundaries; `syncKey` scopes the persisted choice. |
| `StorybookEmbed` | `storybook` selects a different hosted Storybook root; `path` deep-links a story or docs view; `height` sizes an inline embed; `title` labels the iframe; `fullPage` fills the viewport instead of embedding inline. Describe the story in prose. |
| `UpgradePath` | No props or slots; filters recognized upgrade-guide boundaries by a selected range, with a product selector when several guides are available. |
| `StackDiagram` | Show linked layers of the stack; `current` highlights the layer for the product key you pass. |
| `StackJourney` | Use on the stack overview for the fixed product journey; `eyebrow`, `title` and `intro` adapt its heading and opening text, not its steps. |
| `Pulse` | Site activity view; no author props. Keep on the activity page rather than using it as evidence in a product guide. |
| `SamplesHero` | Fixed introduction on the samples landing; no author props. |
| `SampleRoster` | Catalog-driven sample journeys and comparison; no author props. Maintain sample metadata rather than duplicating listings in prose. |

`OsAwareTabs` tries platform detection only if no choice is stored for its `syncKey`. A stored matching label takes precedence; unknown platforms, unusable saved choices or unavailable storage can leave the first tab selected. Readers can select their own tab. Check first visit and a return visit with a saved choice, not only the selection on your machine.

## Product includes and variant tabs

- Put content reused unchanged by product pages in `_includes` and reference it with `[!INCLUDE [Shared setup](./_includes/shared-setup.mdx)]` on its own line. Names are illustrative. The include path is relative to the including page and must stay inside public product docs. Sync inserts the fragment body without its frontmatter or leading H1; a missing include fails sync. The fragment is not a page and needs no navigation entry.
- In supported MDX, `<ChronicleClientTabs snippet="…" />` or `<ArcBackendTabs snippet="…" />` needs no import. `snippet` is a required extensionless ID relative to the configured snippet root; `.mdx` is tried before `.md`. `variants` restricts the tab set to comma-separated registered keys in configured order; omit it for the full axis. `syncKey` scopes the persisted tab-label choice; keep the axis key unless the choices must be independent. There is no `clients` prop.
- An absent snippet omits that tab (sync warns where configured); an unknown variant is rejected and expansion fails if no snippets match. Inspect the rendered tabs and mirror against the intended audience. For a verified unsupported variant in scope, add a snippet that says so, gives the usable alternative and links the tracking issue when available; don't silently omit it. Keep recurring limitations in one series-index table, with action-changing differences at the example.
- The site adds links to the owned snippets where it can resolve them; don't add these links by hand. Variant audits also cover site-owned MDX and constrain direct single-language backend fences. Check each client's setup, signatures, semantics, failure modes and output independently; tabs alone prove none of them.

## Upgrade picker

Only a synchronized product guide at `<product>/upgrading/major-versions.md` feeds the picker. Keep the guide authoritative. Use `### N to M` for each boundary, with integer majors and `to` (not an arrow) in the heading. A recognized guide with no matching headings fails generation. When including the at-a-glance table, use `| [N → M](#n-to-m) | What changes | Brief summary |` with the literal arrow, matching numbers and three cells. To show a title and date, use `**Boundary title** — released YYYY-MM-DD` under that boundary. Start the action with `**You do:**` and text on the same line; wrapped lines continue until the next blank line. Without an action, the picker uses the matching table summary. Check labels, actions and deep links in the picker; keep direct guide links for text readers.

## Preserve the text and citation path

The **per-page Markdown mirror** backs Copy Markdown and open-in-assistant. It is emitted from the site's content, after product synchronization (including includes and expanded client snippets), not from raw authored product files. Site-owned MDX variant tabs also expand for the mirror. Fences and ordinary Markdown stay; MDX imports and custom component wrappers go. The first static `label`, `title` or `text` can become a bold label or, with a static `href` or `link`, a Markdown link. A static `description` follows that label. Plain strings and static string expressions count; computed values and rendered output do not. Component children remain in source order.

`LinkCard` can keep its destination and description, `TabItem` its label and `Badge` its text. A `LinkButton` can keep its body label but lose its `href`; keep an ordinary Markdown link if the destination is essential. An `Aside` loses its `type` and `icon`; a native aside directive keeps its type. `YouWillLearn` and `Recap` lose default headings when no static title was authored. `FullStackTabs` does not emit generated role labels. An untitled `StorybookEmbed` can vanish; a titled one can leave its title but never the story. Put choices, warnings and role labels in prose and keep essential examples in fences.

The **`llms.txt` indexes** point to eligible pages and smaller product or area collections; a mirror can exist without index membership. The **full-text exports** contain bounded page collections: root `/llms-full.txt` is platform-only, products have their own downloads and areas, and family exports are bulk collections, not the default for one task. The platform/product full-text assembly excludes release logs, API pages and 404; other exclusions depend on the export. Do not infer inclusion in one index or export from inclusion in another. Use `cratis-llm-friendly-documentation` for export eligibility, bounded retrieval and citation checks.

Inspect the mirror and the bounded export the reader would choose. Check intended variants, warnings, role boundaries, links and canonical page/heading context. Rendering success does not establish export correctness, citation resolution, runtime behavior or assistant answer quality. Use [reader review](reader-review.md) for an uncoached task attempt.

## Maturity

The site has no maturity convention or maturity badge. Its sidebar pills are
decorative: "Quickstart" on entries labeled "Getting started…" and "Tutorial"
on an entry labeled "Tutorial". Check the owning product's current maturity
and production guidance. If it is verified as experimental or preview, say so
prominently on its index and getting-started page, for example in a
`:::caution` aside, and state only the change and production limits the
product source supports. Don't infer those limits from the roadmap or another
page's label.

Label a preview variant on the first screen of every page that shows it, not
only on its own getting-started page.

## Cross-product compatibility

Use the product's published compatibility guidance and released dependency declarations. Check kernel/client wire requirements separately from API availability, and distinguish a declared dependency range from a pairing you ran. Per API or option, identify verified client, host and dependency constraints where they change what the reader can use. State the pairings you verified; mark unverified pairings as such, rather than inferring support or failure from shared concepts.

## Prompter as a documentation signal

Prompter, the Discord documentation assistant, logs one row per answer: the
surface, cited page URLs, a confidence score, whether it refused, category and
product, and the thumbs-up/down verdict when given. The row holds no question
or answer text and no Discord user ID. A reader's "This should be documented"
action forwards a sanitized excerpt and question link to the configured
maintainer channel when forwarding succeeds. Where issue filing is enabled,
`/issue` shows a preview and requires the reader to confirm before public filing.
When a maintainer channel is configured, a weekly digest posts gap and
thumbs-down counts by product without quoting anyone. Use refusals, low
confidence, negative verdicts and gap forwards, grouped by cited page, to
decide which pages to investigate. Don't claim a reporting dashboard or
stored question text exists.

## Bridges and comparisons

A product-owned bridge maps what the reader knows (CRUD, mediator/controller patterns or UI components) to the Cratis workflow; link that workflow rather than duplicating it. For a technology comparison, disclose who wrote it, name the scope and method, link first-party sources that support concrete claims, avoid ranking and invite corrections. Label uncompiled code as illustrative.

## Structure and publishing

- Check the owning product's review requirements rather than assuming a dedicated documentation reviewer exists.
- Adding or moving a product page requires both a `toc.yml` entry and inbound links. Keep the existing public route or add a permanent redirect and verify the old URL. Changing the site's navigation structure is a separate decision. Check that the rendered page deployed before calling it live.

## Site and series architecture

- Give the site one front door with a start route per product.
- Keep a runnable cross-product capstone separate from each product's short first success.
- Keep one shared, linked glossary; link a term rather than redefining it.
- In a series, give each chapter one visible result or one new concept, in the same domain throughout. Do not manufacture chapters for a small tool.
- When a product changes, review the entry points that lead to it.
- Index guides and scenarios by the situation each solves, with a description and a direct link, not as one linear document.
- In troubleshooting, choose a diagnostic surface the operator has, show the minimal check that decides and the next action, then link the tool reference.

For synchronized product pages, set `title` and `description`; sync also forwards `sidebar` and `tableOfContents`. The site's "On this page" defaults to H2 only. Set `tableOfContents: false` to hide it or supply `minHeadingLevel` and `maxHeadingLevel` to change the range (1–6, minimum no higher than maximum). Set navigation labels and order in `toc.yml`. Site-only fields such as `hero`, `template` and `slug` do not survive product-page conversion.
