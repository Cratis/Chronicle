---
name: cratis-documentation-writing
description: Use when planning a Cratis documentation reader journey or tutorial series, choosing a page's primary purpose and the teaching components that fit it, or reviewing a page's structure with a fresh-context reader. Not for drafting one page's frontmatter, syntax, links and navigation (use cratis-engineering-docs-authoring), verifying examples (use cratis-technical-examples) or writing release notes (use cratis-release-notes).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-documentation-writing/SKILL.md -->

# Documentation writing

## Contents

- What this skill owns
- How documentation reaches the reader
- Default path
- Classify the page
- Capability catalog
- Completion checklist
- References

## What this skill owns

A developer arrives with a job to do, not with an interest in our repository
structure. Start from that job: what did they try, what stopped them, and what
would let them know they succeeded? This skill owns the journey around that
job: the page's primary purpose ([Diátaxis](https://diataxis.fr/)), the route
from an entry point to success, the presentation aids that help the reader act,
and the fresh-context reader review. The owning repository decides placement,
navigation and rendering.

For SDK details, use the installed skill that owns the feature; this writing skill has only site and editorial references.
Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Neighbors own the rest. Read each before the work it covers; an installed skill
is not evidence that its instructions were read.

- `cratis-engineering-docs-authoring`: drafting one page in its owning source
  (frontmatter, syntax, links, `toc.yml`, gates). Read its Explaining code
  guidance before writing prose beside examples, and its multi-client guidance
  before choosing shared prose, tabs or separate procedures.
- `cratis-technical-examples`: verifying code, commands, configuration and output.
- `cratis-release-notes`: release notes.
- If installed: `cratis-llm-friendly-documentation` for discovery and exported
  representations; `cratis-writing-voice-and-cadence` before revising prose.
- Rules `editing-cratis-docs` and `documentation-structure-and-formatting`:
  ownership lookup, redirects, publication and checking the deployed page.

Use Cratis Platform for the umbrella offering and name the component that owns
the task. Do not imply a dependency on all components or claim support that has
not been checked.

## How documentation reaches the reader

The journey is built from what the reader actually receives:

- Product pages are authored in each product repository's `Documentation` folder and
  synchronized into one site; cross-product pages are authored in the site
  repository. The next sync overwrites a synchronized copy, so edit the source.
- Each product has its own sidebar, built from its `toc.yml` labels and order.
  An entry whose label starts with "Getting started" shows a Quickstart pill;
  one labeled exactly "Tutorial" shows a Tutorial pill. The pills are
  decorative and say nothing about maturity.
- "On this page" lists H2s by default. Use task-oriented H2s and override the
  heading range with page-level `tableOfContents` only when the page needs it.
- Shared examples expand from client-owned snippets. Missing snippets omit
  tabs, unknown variants are rejected, and no matches fail. Verify each
  intended tab; use an explicit note for a verified unsupported variant.
- Copy Markdown and open-in-assistant use a per-page mirror. Product mirrors
  reflect synchronized content, not raw authored files. Markdown, code, component
  children and static `label`, `title` or `text` can survive; computed headings and
  interactive output do not.
- `/llms.txt` is a discovery index, not a full-text mirror. Root `/llms-full.txt`
  contains platform pages, not all products; use the relevant product or area
  export for product work. Bulk coverage is filtered (including API, release logs
  and 404), so confirm eligibility and inspect the bounded export the reader will
  use. For retrieval and citation checks, use `cratis-llm-friendly-documentation`.
- Mermaid and event-modeling diagrams are prerendered to SVG when possible,
  with a client-side rendering fallback.
- The upgrade picker reads only recognized guides that conform to its parser
  contract; see Upgrade picker in [Cratis site specifics](references/cratis-site.md).

## Default path

1. Find the authored source, neighboring pages, existing entry points and
   current product behavior. Identify whether the reader is new, migrating,
   troubleshooting or looking up an API, and the question they came with.
2. Classify the page: one primary purpose. Resolve routine audience or type
   choices from the request and neighboring pages; ask only when alternatives
   change the outcome.
3. Trace the route: front door, the product's start route, a first success,
   targeted how-tos, exact reference. Add or move a product page with both
   its `toc.yml` entry and inbound links; preserve the published route or add a
   permanent redirect. Link a next step that continues the task.
4. Plan the first screen. Title, description and opening answer the reader's
   question. The first working path is the convention path, safe on a developer
   machine as written, with no unexplained setup or up-front choice among
   configuration alternatives.
5. Place each prerequisite beside its first use; link required tools to their
   canonical installation before the first command. Distinguish optional
   integration from required setup.
6. Choose presentation aids from the catalog only where they help the reader
   act, understand or recover. A prose-only pass can miss a useful aid; uniform
   decoration obscures one.
7. Draft with `cratis-engineering-docs-authoring`; take every example from
   `cratis-technical-examples`. Never transcribe an API from memory,
   hand-translate an unsupported client, or call a block runnable when it needs
   unstated setup. A substantial walkthrough shows the command and its output.
   Check each client independently: verify prerequisites, API and option support,
   semantics, output and recovery against that client's released source. Use a
   shared procedure only if it works as written for every supported variant.
8. Read the rendered page, its Markdown mirror and the relevant bounded export
   as a newcomer. For a new or materially changed journey, run the
   [fresh-context reader review](references/reader-review.md).
9. Work through the completion checklist.

## Classify the page

| Type | Orientation | When to use |
| --- | --- | --- |
| Tutorial | Learning, a lesson | Guide a newcomer step by step to a successful first outcome |
| How-to guide | Problem-solving, a recipe | Show a competent user how to accomplish one task |
| Reference | Information, a dictionary | Describe the machinery: APIs, attributes, configuration |
| Explanation | Understanding, a discussion | Clarify why something works the way it does, trade-offs, architecture |

- **Tutorial**: one realistic, threaded outcome in one domain; each step has a
  visible result. Name what the framework did that the reader cannot see, then
  link the theory rather than interrupting the lesson. Show the smallest safe
  configuration that runs: bind local services to loopback, label development
  credentials as such, and put host and configuration alternatives in linked
  how-tos. The first snippet is the convention path, with no registration a
  convention already does.
- **How-to guide**: state the goal, prerequisites, steps and a completion check.
  Explain necessary concepts, effects and recovery beside the step.
- **Reference**: exhaustive within its declared scope and terse. Per option or
  API: type, required or optional, default, valid values, return behavior,
  errors and compatibility where applicable. Name verified client, host and
  dependency constraints per item; do not infer parity or repeat defaults in
  examples. Link a working usage example.
- **Explanation**: concepts, trade-offs and design decisions; short examples or a
  diagram can make an effect concrete without becoming a procedure.

A brief prerequisite or explanation may serve the main journey; an exhaustive
lookup belongs on a linked reference page. Many Cratis readers are adopting a
paradigm (event sourcing, event modeling, vertical slices), not only a tool:
link the explanation from the start route, but let the reader reach a first
success before the theory.

## Capability catalog

Choose only what helps the journey. The Teaching components section in
[Cratis site specifics](references/cratis-site.md) inventories component options;
use `cratis-engineering-docs-authoring` for syntax, page layout and gates.

### Journey shapes

- **Start route**: one per product, the shortest path to a first success; a
  "Getting started" sidebar label gets the Quickstart pill.
- **Front door**: the site's single entry with a start route per product; link a
  new product start route from it.
- **Tutorial series**: each chapter adds one visible result or one new concept
  in the same domain; recap only when a longer thread needs reorientation. Do
  not manufacture chapters for a small tool.
- **Series index**: reading order, the one table of backend limitations for the
  series, and production claims that still hold.
- **Cross-product capstone**: a runnable end-to-end application, kept separate
  from each product's short first success.
- **"Coming from X" bridge**: maps familiar concepts to the Cratis workflow for a
  migrating reader; it links to the workflow, never replaces it.
- **Comparison with another technology**: disclose Cratis authorship, define
  scope and method, link first-party evidence, and invite corrections without ranking.
- **"How the backends differ" table**: near the start when readers choose among
  backends: identity source, id and response wire types, default authorization,
  live versus snapshot queries, unsupported features with their tracking issue.
- **Per-client procedure**: when a shared path cannot be run as written in every
  language or host, give each its own coherent procedure; shared concepts do
  not imply shared setup, semantics or support.
- **Scenario or guide index**: indexed by the situation each solves, each with a
  description and direct link, not one linear document.
- **Troubleshooting entry**: a diagnostic surface the operator has, the minimal
  check that decides, the next action, and a link to the tool reference.
- **Upgrade guide**: the product's single source for upgrade actions; match the parser contract only when feeding the site picker.
- **Compatibility statement**: only pairings you verified; say "unverified"
  instead of implying a pairing works or fails.
- **Maturity label**: a preview or experimental surface says so on the first
  screen of every page that shows it.
- **Glossary**: one shared glossary; link a term instead of redefining it.

### Presentation aids

Default to `.md` with Markdown, aside directives and fences; use `.mdx` when a supported component is needed.

- **Aside directive** (`note`, `tip`, `caution`, `danger`): put a consequential prerequisite, risk or limitation before its first consequence; the mirror keeps the type.
- **`Aside`**: a callout when an MDX component is needed; put the warning in the body, not only the type or icon.
- **Product include fragment**: reuse identical product-owned content inline when several pages need it; no separate navigation entry.
- **`Steps`**: an ordered, untabbed procedure.
- **`ChronicleClientTabs`**: client-owned Chronicle examples for a shared task; verify that each intended variant appears.
- **`ArcBackendTabs`**: backend-owned Arc examples for a shared task; keep outside `Steps`.
- **`Tabs`**: group independent alternatives, keeping shared prerequisites, required steps and warnings outside the tabs.
- **`TabItem`**: label and teach one alternative with its own complete prerequisites.
- **`FullStackTabs`**: show corresponding backend/frontend examples; name both roles in prose and keep required actions sequential.
- **`OsAwareTabs`**: parallel OS procedures; a stored choice takes precedence over detection, and selection can fall back to the first tab.
- **`YouWillLearn`**: open a tutorial chapter with its outcomes.
- **`Recap`**: close a tutorial chapter and link the next one.
- **`TopicHero`**: banner for a product or section landing.
- **`Card`**: summarize a peer concept or choice without making the whole card a link.
- **`CardGrid`**: lay out related cards when readers choose among peer tasks.
- **`LinkCard`**: present a destination and why to visit it.
- **`SimpleCard`**: link a landing-page feature card with an icon and body.
- **`Badge`**: mark a short status inline when prose alone is easy to miss; never signal a limitation by color alone.
- **`Code`**: render a code string from MDX only when a fence cannot carry it; its `code` prop does not survive the mirror.
- **`Icon`**: add a visual cue; label a meaningful icon and keep essential meaning in prose.
- **`LinkButton`**: emphasize a primary onward link, not a control that performs an action.
- **`FileTree`**: show where files sit when layout matters.
- **`StorybookEmbed`**: embed a live story; a static title can survive but the story does not, so describe it in prose.
- **`UpgradePath`**: filter guide-derived upgrade steps by product and range on a site planner page; link the guide for text readers.
- **`StackDiagram`**: show related platform layers; use `current` when highlighting the product the page teaches.
- **`StackJourney`**: show the fixed product journey on the stack overview; keep task-specific journeys in prose.
- **`Pulse`**: show site activity on the activity page, not as evidence in a product guide.
- **`SamplesHero`**: use the fixed introduction on the samples landing page.
- **`SampleRoster`**: show the sample catalog and comparison on the samples landing page; maintain catalog data rather than copying listings.
- **Mermaid fence**: show relationships, sequences or state transitions when clearer than prose; also state essential relationships in text.
- **`eventmodeling` fence**: show an event-model timeline of screens, commands, events and read models.
- **Fence `title`**: name a file or terminal context when the reader needs to know where code belongs.
- **Table**: comparisons and lookups, not reasoning.
- **Image**: a screenshot or diagram with alt text stating what it shows. For a screenshot or recording of a Cratis tool, capture it with `cratis-product-screenshots`.

### Review and evidence

- **Newcomer reread**: find the page, begin without hidden prerequisites,
  recover from a common mistake, recognize success.
- **Fresh-context reader review**: an uncoached task attempt with only the page
  and its stated links; required for a new or materially changed journey, or
  reported as unavailable.
- **Review lenses**: newcomer, experienced developer, operator, AI/text reader,
  security/trust boundary, accessibility/visual/editorial; choose those that
  can expose this page's gaps.
- **Evidence levels**: comprehension, source checking, compilation, runtime,
  deployed; one never stands in for another.
- **Mirror and bounded export check**: confirm the intended variants, warnings, roles, links and canonical citation context survived.
- **Seeded UI check**: exercise a seeded system and compare what appears with
  the prose; recommended for a page describing a UI.
- **Reader signals**: support questions, Prompter refusals, low confidence,
  thumbs-down verdicts and documentation-gap forwards, grouped by cited page.
- **Site gates**: the site build and its link, SEO, prose and variant checks,
  run as `cratis-engineering-docs-authoring` describes.

## Completion checklist

A page is done when:

- It has a deliberate primary purpose; supporting context helps the reader
  proceed, and substantial digressions link to their own pages.
- The audience and goal were identified first, and the first screen serves
  that goal. The first working path needs no unexplained setup and is safe to
  run on a developer machine as written.
- Examples teach intended idioms and relevant traps without turning a tutorial
  into a list of alternatives; they are source-verified, complete at their
  stated scope and show a checkable result. Explanations of what happened match
  the backend the reader built.
- Security, privacy and data-loss claims ("never logged", "encrypted", "safe to
  retry") are checked in the implementation; narrow or drop one that cannot be
  shown.
- Recovery links at likely failure points are source-backed; no invented error
  messages or recovery commands.
- Entry point, terminology and next-step links fit the surrounding docs. Added or
  moved product pages have navigation entries, inbound links and working routes.
- Adding a backend or client also updated cross-product and site pages that the
  product's own checks don't scan: single-language claims, C#-only APIs shown as
  universal, and series indexes whose order or claims no longer hold.
- A new or materially changed journey has fresh-context reader evidence or
  reports it as unavailable. Guessed prerequisites are gaps, not success.
- Internal links resolve, external links are real, diagrams are valid, and the
  Markdown mirror and relevant export carry the essential meaning. Every intended
  tab is visible and its example or explicit support boundary is verified.
- The file ends with a single trailing newline.

## References

- [Cratis site specifics](references/cratis-site.md): before writing a Cratis
  product or site page. Teaching components, the Markdown mirror, maturity,
  compatibility, Prompter signals, bridges and comparisons, publishing.
- [Writing guidance](references/writing-guidance.md): when drafting or revising
  prose, handling reader feedback, maintaining an existing page, or before
  putting editorial research anywhere public.
- [Fresh-context reader review](references/reader-review.md): for a new or
  materially changed journey.
