---
name: cratis-technical-examples
description: Use when adding or reviewing runnable Cratis examples, tutorials, client snippets or command and output pairs. Not for organizing a documentation page (use cratis-documentation-writing).
license: MIT
metadata:
  cratis-hint-paths: "**/Samples/**/*.{cs,ts,tsx}"
---
<!-- cratis-ai-managed: skills/cratis-technical-examples/SKILL.md -->

# Technical examples readers can trust

A reader will paste the example before they read its explanation. Make that
first attempt work, and show how to tell. A substantial tutorial should have a
real project behind it; a five-line illustration need not become a new sample
repository. This skill owns the example workflow, not the owning product's
language-tab layout or documentation site implementation.

## Explain the evidence and the handoff

Make the scope and assumed setup clear for code, commands and configuration;
shared setup can be established once for a sequence. During verification, ask
which component owns the effect, which host runs it, how identifiers connect
steps, and what result, defaults, limitations or recovery the source establishes.
These are private verification questions, not an inventory to publish after
every example. Explain a missing or consequential connection where the reader
needs it, keeping important warnings before the affected action and limits
beside the behavior they qualify. A plausible block followed by a product-name
list is not a causal explanation.
Preserve real package IDs, API names and wire types rather than translating
them into umbrella branding.

Keep source checking, compilation, runtime observation and deployed behavior
separate in the private change note. A source-verified command is not a command
you ran; expected output is not observed output. For a new or materially changed
journey, use `cratis-documentation-writing` in `cratis/documentation` for a fresh-context reader review.
That comprehension check cannot replace any example gate, and an unavailable
reader review must not be claimed as completed.

Choose a short verified illustration by default. Read [source and format](references/source-and-format.md) when a maintained sample, language tabs or a full application better demonstrate the behavior.

## Build the example as a reader would

1. Decide what the example demonstrates and what it deliberately omits. Check
   the current release, not an arbitrary sibling checkout.
2. Start with a working program, spec, or focused use of the public API. Model
   the product's intended idioms, not just a way that happens to compile. Name
   a common non-idiomatic trap where it helps the reader avoid a likely mistake.
   Check
   packages, imports, namespaces, required attributes, method receivers and
   overloads against product source. Invented *domain* names are fine;
   invented framework APIs are not.
3. Show enough context to paste and run: required setup, the file or project
   location, a language-tagged fence, commands in execution order, and expected
   output or resulting state. Do not hide essential steps behind `// ...`.
4. Run the owning build/spec or snippet extractor and the sample command where
   feasible. Make the expected result an assertion or inspectable output, not
   just 'the command exited 0'. A rendered code fence proves syntax highlighting,
   not compilation or behavior.
5. Check documentation links, accessibility of diagrams/images, and that the
   extracted block still matches the compiled source. For a sample that uses
   external services, name their setup and the check that could not run.
6. Record the source revision and verification scope in the change summary,
   not as a permanent receipt embedded in the page.

## Show only actionable prerequisites

For evergreen Cratis examples, use the current released API without package
pins or version history. State any non-Cratis runtime, deployment or security
constraint the reader must act on. Keep exact tested revisions, unrun checks
and tool output in the change report, not in the example. A release-specific
migration guide is a separate artifact: use `cratis-release-notes`.

Read [verification scope](references/verification-scope.md) before using a snippet or site validator. For packaged APIs, use [C# package checks](references/csharp-package-checks.md) for `.csproj` and [TypeScript package checks](references/typescript-package-checks.md) for `package.json`. For other SDKs use the owning SDK’s published artifact and tooling, not a C# or TypeScript check.

## Stop conditions

Do not claim a sample is runnable when a dependency, runtime, credential,
external service, supported client, or version needed to reproduce it is
unknown. Do not silently replace a source-verified example with plausible
looking pseudo-code. Identify the missing check or narrow the claim instead.
