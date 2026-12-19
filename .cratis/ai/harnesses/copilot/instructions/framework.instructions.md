---
applyTo: "**/*.cs,**/*.ts,**/*.tsx,**/*.go,**/*.kt,**/*.kts,**/*.java,**/*.ex,**/*.exs,**/*.csproj,**/package.json,**/go.mod"
paths:
  - "**/*.cs"
  - "**/*.ts"
  - "**/*.tsx"
  - "**/*.go"
  - "**/*.kt"
  - "**/*.kts"
  - "**/*.java"
  - "**/*.ex"
  - "**/*.exs"
  - "**/*.csproj"
  - "**/package.json"
  - "**/go.mod"
profile: framework
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/framework.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Platform sources

This repository is a Cratis library or tool, not an application built on one.

- Lay out packages by what they build, matching the area being edited; never add application commands, read models or slice folders to library source.
- Make the ordinary call correct without knowledge of the implementation; require explicit input only for a genuinely different behavior.
- Treat every public type, attribute, wire or persisted shape, generated output and CLI option as a contract: find its consumers before changing it, and label a removal, rename or changed result as breaking.
- Change the generator, never its generated output, because the output ships as public surface. Keep generators incremental and prefilter analyzers syntactically before any semantic bind, computing shared evidence once per compilation, because they run in every consumer's build.
- Match the primary implementation's semantics in an alternate one (in-memory, another store), including values that mean "do not narrow", because specs run against it.
- Fail loudly from an unimplemented member; a stub returning a completed task or an empty result lets a spec pass on work that never happened.
- Give new public API at least one spec through its public entry point, because uncovered public surface is where silent breakage lives. Run the existing focused check that covers the change.
- Keep applicable builds at zero warnings, and update product documentation in the same change as a public-facing change.
- Keep package dependencies pointing inward: a core package never depends on a product built on it.
- Answer an architectural question from the repository's own documentation, not from a single call site.

Locate the contract and its focused check with `cratis-platform-contribute-change` and prepare the release note and label with `cratis-platform-prepare-release-pr` (both in `cratis/engineering/core`). C# conventions, alternate implementations and sentinels: `cratis-engineering-csharp-conventions` (in `cratis/engineering/csharp`).
