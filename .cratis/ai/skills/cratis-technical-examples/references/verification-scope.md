<!-- cratis-ai-managed: skills/cratis-technical-examples/references/verification-scope.md -->
# Example verification scope

## Contents

- What each gate proves
- A compiling tab is not a working tab
- Screenplay examples
- Components Storybook examples
- Report coverage
- Read released source
- Resolved versions and digests

## What each gate proves

| Gate | Selection and evidence | Does not prove |
|---|---|---|
| Markdown lint | Included Markdown files pass style checks | Rendering or fence compilation |
| Site build | Synced pages render and their configured tab macros expand | Fence compilation or execution |
| Snippet validator | Eligible ids and fences compile against repository source; some validators also select files to run (see Snippet contract and Gates in your language reference) | Public package resolution or coverage of skipped ids |
| Page-example compilation | Only fences the owning checker selects, by its own rules such as a safe file-name title or a validation directive (see Page examples in your language reference) | Untested fences, published package resolution, startup or behavior |
| Source cross-check or extract equality | The selected symbols, literals or excerpts match what that check compares | Compilation or behavior; a symbol check is not an equality check |
| Package check | The example builds in a consumer with the published artifact | Behavior |
| Sample build | The sample's own build targets compile | Execution or equality with the page |
| Spec or runtime run | Selected assertions pass, or you inspect the claimed result in the exercised configuration | Untested behavior, equivalence to an unverified extract, or deployment |

Look for the owning repository's validator before you design a new checker.
Read the validator's output for its count and its exclusions. Unsupported
markers, excluded folders and blocked toolchains are not proved compilable just
because the run passed. When a dependency is missing, the check was not run:
name the missing toolchain and rely on the repository's required CI gate.

## A compiling tab is not a working tab

For each client, exercise the part of the stack the page describes. Assert
or inspect the result: for example, registered artifacts, the named proxy
files and types, or a live update or constraint rejection against a real
kernel and sink. Exit 0 without an assertion or inspected result is not
runtime evidence.

Give the reader one small success first, then link to a fuller sample when they
need it. A small maintained set of examples beats a large, unmaintained
gallery. Update examples together with public API changes and whenever a
reader reports that a pasted example failed.

## Screenplay examples

- **Source validation:** run `cratis screenplay validate <model-root>` against
  the example's complete set of `.play` files. Confirm it parsed, merged and
  passed source validation; this does not bind the model. Check the effective
  validation options: a clean `--scope` is not a whole-application pass, and
  `--print-gate` reports settings without validating anything.
- **Executable binding:** when the example promises a model ready to bind,
  run `cratis screenplay validate <model-root> --executable`. Ensure no scope
  is effective, including one set by the model's gate file. Inspect binding
  diagnostics and confirm binding passed. This also checks implementation
  attachments but does not render or run the application.
- **Target admission:** add `--target cratis` only when the example claims
  readiness for the Cratis rendering target. Confirm admission passed, not
  skipped (for instance by `--no-render-admission`). Admission is not proof
  that a rendered application builds or runs.

## Components Storybook examples

Use a colocated `*.stories.tsx` story for an interactive component example;
set its public inputs with story args and use `play` to assert the outcome
of the documented interaction. Use representative fixtures, not real data.

- **Build and discovery:** after the Components dependencies and renderer
  workspaces are ready, run `yarn workspace @cratis/components.storybook build`
  and `yarn workspace @cratis/components.storybook verify-indexes` from the
  Components root. Confirm the story is in the built index. After an
  intentional story identity change, run `yarn generate-inventories` and
  review the resulting inventory diff. An indexed story is not a tested story.
- **Browser behavior:** with Playwright Chromium installed, run
  `yarn workspace @cratis/components.storybook test-storybook`. The matrix
  runs stories in light and dark appearances with accessibility checks;
  non-built-in previews select renderer-sensitive stories and apply their
  story exclusions. Confirm your story ran in the configuration you claim
  and its result was asserted or inspected. A preview build cannot substitute.
- **Published example:** verify the documented imports in a consumer with
  the published package; a story can use local modules that are not exported.
  If the page copies code from the story, check the copy separately.

## Report coverage

In the private change note, map every changed fence, command, configuration
block and output to the release tag and to the validator, page-example check
or sample that covers it. Mark blocks that no gate covers and checks you did
not run. Source-equal, compiled and observed at runtime are different
results, so report each one separately. Keep tested revisions, tool output and
unrun checks in that note, never in the page.

For a large page, give each delegated reviewer a separate set of snippets.
Reconcile their evidence before you publish.

## Read released source

Identify the latest published release in the package registry or the
publisher's release records. Match that artifact to its source tag or recorded
revision. Local tag ordering is only a list of candidates: it can put an
unpublished or stale tag first. If the publication cannot be matched to source,
report the gap rather than using the working branch as release evidence.

Read the identified source without checking it out:

```bash
git -C <product> grep -n <symbol> <release-ref> -- <path>
git -C <product> show <release-ref>:<path>
```

Check the declaration, its receiver, constraints and imports, and a real call.
The name existing is not enough.

## Resolved versions and digests

Keep resolved dependencies in the sample's manifest or lockfile, and check
that the current dependencies work together rather than assuming every newest
package does. Publish a requirement in reader-facing text only when it changes
what the reader must install, write or deploy. Keep an artifact digest in a
command when reproducibility, security or deployment policy needs it, and
otherwise keep the tested digest in the private change note. Never turn a
production command into a floating deployment while removing test receipts.
