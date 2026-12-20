---
name: cratis-technical-examples
description: Use when writing, changing or reviewing a Cratis code example, client snippet, sample, tutorial step or command-and-output pair that must compile, run and match the latest released API. For application or operations code, use the owning feature skill instead. Not for a page's structure, frontmatter, links or tab-macro placement (use cratis-engineering-docs-authoring) or for planning a reader journey or series (use cratis-documentation-writing).
license: MIT
metadata:
  cratis-hint-paths: "**/Samples/**/*.{cs,ts,tsx}"
---
<!-- cratis-ai-managed: skills/cratis-technical-examples/SKILL.md -->

# Technical examples readers can trust

## Contents

- How example verification works
- Choose the form
- Default path
- Capability catalog
- SDK specifics
- Stop conditions

A reader pastes an example before reading the explanation around it. Every
example claims that this API, called this way, in this setup, produces this
result. This skill makes that claim true against the latest release and keeps
an honest record of how far it was checked. Snippet ids and domain names here
are illustrative.

## How example verification works

Code reaches Cratis readers by four routes, each with its own gate:

- **Inline fence on a page.** Markdown lint checks style; the site build checks
  rendering and tab expansion. Neither compiles the fence. An SDK's
  page-example checker only covers fences it selects (see Page examples in
  your language reference).
- **Client snippet.** Each client repository keeps one file per example at
  `<docs>/client-snippets/<id>.md`, where `<docs>` here and below is that
  repository's `Documentation` folder. A shared product page names the id
  in a tab macro. The site sync then expands it into one tab for each client
  that has the file and adds a link to that snippet's source. Each client
  repository's snippet validator compiles its own snippets in CI.
- **Extract from a maintained sample or spec.** The page shows part of it.
  Check extract equality separately from building the sample or running its specs.
- **Runnable tutorial.** Assemble and run the steps as published, then assert
  or inspect the promised result.

Behavior that changes what you can claim:

- A snippet validator compiles against the client repository's own source, not
  the published package. Some validators only compile. Where one also runs
  snippets, your language reference says what it runs. A snippet can compile
  there and still fail for a reader when the API is internal or not exported,
  so packaged APIs need a separate package check.
- When a client has no file for an id, its tab is dropped with a sync warning.
  An id that no client has fails the sync. A missing tab never proves that a
  client lacks the capability.
- The site's aggregate variant check runs the validators configured for its
  variants. A recognized missing-toolchain result is reported as blocked; the
  CI form also fails on those results. Count only validators that actually ran.
- Report lint, rendering, source equality, compilation, runtime observations
  and deployment separately.

## Choose the form

| Form | Choose when | What proves it |
|---|---|---|
| Short verified illustration (default) | One point in a few lines on an SDK's own page | Released-source and compile checks; use the page-example checker if it selects the fence |
| Client snippet | Code on a shared product page, where each client's API differs | The owning client's snippet validator, for the changed id |
| Maintained sample or spec extract | A multi-step tutorial, a long example or a claim about runtime behavior | Extraction or equality check and a sample build; run and check the result for a behavior claim |

A whole sample application or a tutorial assembled from snippets is an
off-path choice. Use one only when the reader must run an application end to
end. Read [source and format](references/source-and-format.md) when choosing
between these forms or writing tabs for several clients.

## Default path

1. State the single behavior the example demonstrates and what it leaves out.
   Done when it fits in one sentence.
2. Resolve each product's actual published release, not the highest local
   tag. Follow Read released source in [verification scope](references/verification-scope.md).
   Check the declaration, its receiver, required attributes or decorators,
   imports, overloads and one real call. Done when every framework symbol in
   the example matches a released declaration and a real use.
3. Write the product's idiom. Lead with the conventional pattern and omit
   arguments whose value equals the default. Keep real package ids, import
   paths, namespaces and wire types. Use domain concepts instead of primitives
   for domain values, and show every essential step instead of hiding required
   code behind an ellipsis. Invented domain names are fine; invented framework
   APIs are not. Name a non-idiomatic trap only where a reader is likely to
   fall into it.
4. Make it reproducible. Give the prerequisites, the file or project location,
   a language-tagged fence, commands in execution order, the expected output or
   resulting state, and what to do when that result does not appear.
5. Run the gate for this form (see the catalog). Confirm the exact example
   was selected by checking the selection rule and any count or listing.
   For a runtime claim, assert or inspect the expected output, state change
   or failure. Exit 0 alone does not prove any of these results.
6. For a packaged API, run the package check from your language reference.
   Done when the documented import, namespace or type resolves from the
   published package.
7. In the private change note, map each changed fence, command and output to
   the release tag and the gate or sample that covers it. Mark blocks no gate
   covers and checks you did not run. Never put that record in the page.

## Capability catalog

### Example forms

- **Inline fence:** a short illustration on any page. Verify it by reading
  released source, and compile it in a scratch consumer when the API is
  packaged.
- **Titled whole-file fence:** give a complete file a file-name title; title
  a partial block as an excerpt. A title selects compilation only where
  the page-example checker uses titles (see Page examples in your language
  reference).
- **Client snippet:** code for a shared product page. See Client snippet
  contract below.
- **Sample or spec extract:** use this for long or multi-step examples. Keep
  an extraction or snippet-equality check next to the sample and run it in the
  sample's CI. A manual comparison is a one-time review, so say that when it is
  the only check.
- **Sample application:** use this when the reader must run a whole
  application. Use one realistic domain and give the prerequisites, a run
  command, a starting state, a way to reset it and a visible result. List the
  resources and costs it creates and any security shortcuts that make it
  unsuitable for production. Never use real credentials or personal data.
- **Tutorial assembled from snippets:** where the SDK has one, CI builds the
  tutorial in an empty folder from the published snippet files, then runs it
  against real infrastructure (see Tutorial check in your language reference).
- **Command and output pair:** verify the command, flags and output shape
  against the released tool. Run it and inspect its output when claiming a
  result; do not infer that Markdown checks ran the command.

### Client snippet contract

- **File and id:** `<docs>/client-snippets/<id>.md`, or `.mdx` only
  when the file itself needs MDX. The id is the path without its extension and
  is the same in every client repository. A `.md` file and an `.mdx` file with
  the same id fail as duplicates.
- **Fences:** most validators require exactly one fence in the client's
  language; some accept several. The site renders the whole file body as the
  tab, so prose outside a fence shows there too (see Snippet contract in your
  language reference).
- **Unsupported snippet:** use a `text` fence containing `does not support this
  workflow yet` only if the owning validator accepts it. An accepted marker
  is skipped, not compiled. If it is rejected, follow the omission and
  reporting procedure in your language reference.
- **No absence claims in shared prose:** never state on a shared page that a
  client cannot do something, because the claim goes stale when the client
  gains the capability. Describing a different shape for the same capability
  is fine. Chronicle's authoring check counts absence phrases against a
  baseline that may only go down.
- **Consistent tabs:** use the same domain type names in every tab and one id
  type per concept across a series. Scope any sentence about a single client to
  that client's tab.
- **No `legacy/` snippets:** the site check allows none, and some validators
  skip that folder, so code there would publish uncompiled.
- **Referenced ids:** an unreferenced snippet, or a validator inventory or
  context entry without a file, fails wherever the repository checks for it.
  Delete the snippet or reference it.
- **Compile context:** a fragment such as statements or class members, rather
  than declarations or a whole file, needs the context entry its validator
  expects, such as wrapping kind, prelude, fixtures or host. See Snippet
  contexts in your language reference.
- **Placement:** macro syntax, the `variants` and `syncKey` attributes, and
  where tabs may appear belong to `cratis-engineering-docs-authoring`.

### Gates

- **Snippet validator:** run `python3 <docs>/validate-client-snippets.py`
  from the owning repository root when changing its snippets, where provided.
  A pass covers only ids selected for compilation (see Gates in your language
  reference).
- **Validator self-test:** where supported, `--self-test` plants a defect and
  fails unless the validator catches it. Run it after changing the validator,
  its contexts or its fixtures.
- **Repository docs check:** `bash <docs>/verify-markdown.sh`, where
  present, runs markdownlint plus checks that differ by repository, such as
  links, authoring rules or snippet compilation. Never assume it compiled
  anything.
- **Site checks**, run from the site repository's `web/` folder:
  - `npm run variant-docs:check` runs the shared-page audit, the legacy and
    overlap ratchets and configured validators. Recognized blocked toolchains
    only warn.
  - `npm run variant-docs:check:ci` also fails on blocked validators.
  - `npm run audit:variant-docs:strict` audits shared pages without the
    baseline.
  - `npm run build` checks rendering and macro expansion, not compilation.
  - `npm run check` runs the build, the variant check, docs, SEO,
    Markdown and prose lint, and internal and external link checks.
- **Fresh-context reader review:** for a new or materially changed journey,
  use `cratis-documentation-writing`. The review does not replace any gate,
  and an unavailable review must not be reported as done.

### Source, package and runtime evidence

- **Released source read:** see step 2. Use the coverage table in
  [verification scope](references/verification-scope.md) to report what each
  gate actually proved.
- **Chronicle kernel grain example (C# only):** check silo-to-silo method and
  serialized payload compatibility, not just snippet compilation (see Grain
  contract examples in your language reference).
- **Screenplay CLI example:** distinguish source validation from executable
  binding and a running application (see Screenplay examples in
  [verification scope](references/verification-scope.md)).
- **Components example:** use a Storybook story for interactive behavior and
  check it in the browser (see Components Storybook examples in
  [verification scope](references/verification-scope.md)).
- **Package check:** confirm a packaged API resolves from the published
  artifact (see Package checks in your language reference).
- **Runtime claim:** exercise the relevant application and infrastructure,
  directly or through the SDK's runtime snippet or tutorial check. Assert or
  inspect the promised live update, rejected operation, registration, generated
  file or other result.
- **Compiles but fails at runtime:** keep broken code out of the published
  tab. Publish working code, and link the tracking issue in a comment beside
  that code and at the maintained sample or its regression test.
- **Workaround:** when an example works around a defect, check whether the
  latest release has fixed it, and retire the workaround if so.
- **Generated or synchronized copy:** never hand-edit a generated proxy or a
  synchronized docs copy. Change the source it comes from.

## SDK specifics

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

For snippet work, the project is the client repository that owns the snippet.
When no reference is installed for that client's language, use that
repository's own snippet validator and published artifact. Never adapt another
language's checks.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

## Stop conditions

- **Unknown reproduction requirement:** a dependency, runtime, credential,
  external service, supported client or version is unknown. Do not call the
  example runnable. Name the missing check or narrow the claim.
- **Unverifiable API:** a framework API cannot be found in the latest release.
  Remove it or ask; never replace a verified example with plausible-looking
  pseudo-code.
- **Missing client implementation:** use its unsupported marker only where
  accepted; otherwise omit the snippet and report the gap as described in your
  language reference. Never guess a translation.
- **Version-specific migration:** a release-specific migration guide is a
  separate artifact. Use `cratis-release-notes`.
