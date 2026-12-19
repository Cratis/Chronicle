---
name: cratis-platform-contribute-change
description: Use when changing a shipped Cratis platform, SDK, compiler, renderer, CLI or MCP contract and the work needs owner routing, compatibility checks and consumer proof. Also for moving the pinned versions of Cratis products a platform repository consumes, such as the Stage, Screenplay and Scene set in Studio. Not for building an application feature (use cratis-platform-deliver-slice), preparing a release PR (use cratis-platform-prepare-release-pr) or choosing and monitoring CI gates (use cratis-engineering-ci-gates).
---
<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/SKILL.md -->

# Change the contract where the platform owns it

## Contents

- What a platform change is
- Choose this skill or another
- Default path
- Orientation sources
- Contract surfaces
- Checks
- Documentation and capability claims
- Cross-repository impact
- Report and hand off

## What a platform change is

A Cratis platform repository builds what other code consumes: packages, the Chronicle kernel and its clients, Arc's pipelines and generators, the Screenplay compiler and tools, Stage, the `cratis` CLI, MCP servers and the SDKs that bring Chronicle and Arc to other languages. Everything a consumer can observe is a contract: public types and members, attributes and annotations, options and defaults, wire and persisted shapes, generated output, diagnostic codes, CLI commands and options, MCP tools, the specification vocabulary, the Screenplay language and documented examples. Consumers are applications, the other platform repositories, other-language SDKs that mirror a reference implementation, and clients generated from a contract.

Platform source is laid out by what it builds (kernel and clients, one folder per component, one module per package), never by application feature slices. Keep the structure of the area you edit.

A change is done when the owner of the contract is changed, every consumer still works or the break is declared, a check crosses the boundary consumers use, and the documentation shows the new behavior.

## Choose this skill or another

| Situation | Use |
| --- | --- |
| Changing what a platform repository ships | this skill |
| Building a feature in an application that consumes the platform | `cratis-platform-deliver-slice` |
| An application needs a fix that belongs in a platform repository | open an issue in that repository instead of a silent workaround (`cratis-engineering-issue-hygiene`) |
| Writing the release-note body, choosing the release label or explaining a pending batch | `cratis-platform-prepare-release-pr` |
| Picking local checks that match CI, or waiting for the run of a pushed head | `cratis-engineering-ci-gates` |
| Proving an unreleased platform change in a downstream repository | `cratis-engineering-local-cross-repo-verification` |
| Recording a significant contract, scope or architectural decision | `cratis-engineering-decision-record` |
| Writing the documentation page, or a snippet or sample that must compile | `cratis-engineering-docs-authoring`, `cratis-technical-examples` |
| Changing a convention shared across a profile | the owning shared rule or skill in the Cratis AI corpus (`cratis-ai-corpus-authoring`), never a managed copy inside a product repository |

## Default path

Names in examples are illustrative. The running example is the promise "a caller can tell a command refused by validation from one refused by authorization".

1. **Orient.** Read the repository's project index, every concern it lists, its commands concern and any decision record covering the area (see Orientation sources). Locate the package, endpoint or executable the caller actually uses. From a nearby public member, command or CLI operation, follow inward to the implementation and outward to its documentation page and its caller-facing spec.
2. **State the promise.** Before editing, write the input, today's result and the expected result. This sentence is what the check proves and what the release note describes.
3. **Find the consumers and classify the change.** List everyone who reads the surface: callers in the repository, generated clients, other-language SDKs, downstream platform repositories, stored data and running clusters. Classify each affected surface as additive, behavior change or breaking (see Contract surfaces). A source-compatible change can still break a wire reader or a stored document. Record a decision first when the change is significant or hard to reverse.
4. **Change the owner.** Edit the implementation that owns the contract. Follow the surrounding package's naming, layout, targets and dependency direction; a core package never depends on a product built on it. If the surface is generated, change the generator or its source, regenerate with the repository's command and commit the regenerated files the repository tracks. Keep alternate implementations (in-memory, another store, another adapter) semantically equal to the primary one, and make an unimplemented member fail loudly instead of returning an empty success.
5. **Prove it at the boundary.** Run the cheapest check that crosses the boundary consumers use (see Checks). For the example, execute the command under the refusing policy and assert the public refusal reason, not a log line and not merely that it failed. Extend an existing spec where one fits; new public API gets at least one spec through its public entry point. For an internal refactor, run the nearby unchanged behavior spec instead of adding a spec per moved member.
6. **Update documentation and claims.** In the same change, update the caller's guide or reference beside its peers, showing the changed input and the observable result. Follow the product's navigation for a new page. If an old result or syntax stops working, write the migration and declare the break.
7. **Carry the impact across repositories.** Open an issue in every repository that must adapt and link it from the pull request. When a downstream repository must prove the change before it ships, verify against locally built packages.
8. **Report and hand off** (see Report and hand off).

## Orientation sources

- **Project index** (`.cratis/ai/rules/project.md`) - lists the repository's project-owned concerns; read every listed concern before editing, because they override conflicting shared guidance.
- **Path-scoped concerns** - some concerns apply only to a path (for example only the kernel); obey them whenever you touch that path.
- **Commands concern** - the repository's build and test entry points; use them rather than guessing a solution-wide command.
- **Repository context document** - some repositories keep their canonical project context in the `Documentation` folder and point to it from the project index; read it when the index says so.
- **Contributor guide** (the `contributing` folder under `Documentation`, where present) - preflight, integration tests, client ownership and issue labels.
- **Decision records** (the `decisions` folder, where present) - consult before changing anything they cover; a new significant decision gets its own record.
- **Managed corpus files** - files listed in `.cratis/ai.manifest.json` are installed and refreshed by `cratis ai install` and `cratis ai update`; never hand-edit them, change the shared guidance in the corpus instead. Project rules outside the manifest belong to the repository.
- **No project index** - fall back to the README, the `Documentation` folder and the steps of the CI build workflow.
- **Work records** - plans, research, status and handovers stay in the git-ignored `.ai-work` folder; durable follow-ups become issues and durable decisions become decision records.
- **Repository map** - read the [platform repository map](references/repositories.md) to find the contract owner and its entry checks, including the separate product MCP servers, the model-first toolchain and CLI registration.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

## Contract surfaces

Each line says what the surface is, what breaks it and what the platform requires. Unless a line or the repository's release policy says otherwise, a breaking change is released only under `major`, and the pull request says what consumers do instead. The Go SDKs are pre-stable: a break there ships under `minor` with migration notes.

- **Public types, members, component properties, attributes and options** - removal, rename, a narrowed input, a changed result or a changed default breaks callers; additions with a safe default do not.
- **Public-API baseline files** - where a repository keeps a checked-in dump of its public binary interface, regenerate it in the same change; the build rejects drift. A passing baseline check proves shape, not behavior.
- **Generated output** (proxies, gRPC contracts, proto and descriptor sets, generated client contract packages, checked-in sample output) - consumers use it verbatim, so change the generator or its source, never the output; generation must be deterministic. Keep the header that marks a file as generated: a linter or formatter that rewrites it erases that marker.
- **Chronicle client wire contract** - for derived services, change the kernel's command or read-model artifact, build kernel Core, then rebuild Contracts to generate proto files and the descriptor set; inspect both diffs. The Observer service is the exception: change its handwritten contract and matching service implementation, then regenerate from Contracts. Do not patch generated output. Keep wire compatibility within the major release line.
- **Chronicle persisted storage formats and job contracts** - stay compatible in every minor and patch. Stored state that must move to a new shape is migrated by a kernel startup patch, which runs once, in version order, before the kernel's services start.
- **Chronicle kernel grain contracts** - nodes of two releases call each other during a rolling upgrade, so a grain method is identified by its interface, name and parameter types, not by whether callers still compile. A rolling-compatible change only grows: add a method beside the old one, let the old one forward to it, raise the interface's version, never move or rename a grain interface or grain class, and let grain state and payload types only gain properties and enum members. A change that breaks cross-release calls ships in a minor only as a declared stop-start deploy (an exact release-note sentence, a waiver entry and the regenerated grain contract manifest and payload snapshot).
- **Arc HTTP contract** - Arc on .NET is the reference implementation and its HTTP contract page is the language-neutral wire contract for every Arc SDK; client-visible behavior must keep working with Arc's own frontend client. Parity means the same observable behavior in idiomatic form, never ported mechanics; documented deliberate safety differences stay as they are.
- **Diagnostic codes** (analyzers, generators, compilers) - permanent: never reuse or renumber one. Where a repository tracks analyzer releases, list a new id in its unshipped release-tracking file; where the product documents its diagnostics, add the page.
- **Specification vocabulary** (Specifications) - a change alters what a passing spec means in every Cratis repository; treat it conservatively and keep naming identical across the test-framework flavors.
- **Screenplay language** - a syntax, diagnostic or semantics change follows the toolchain from compiler and semantic execution through transport, MCP, CLI, editors, documentation and samples; see Model-first tools in the map.
- **Stage renderer and publisher** - prove semantic admission and deterministic artifact plans separately from destination compatibility and managed writes; use both checks for any change to emitted or removed artifacts.
- **CLI registration, help, completion and descriptor** - commands, options and machine-readable effects are public contracts; update the declaration and prove `cratis llm-context` as well as the actual invocation.
- **Shipped MCP tools** - change names, schemas, descriptions, visibility, admission and execution where the serving product owns them; Studio, Direct and Chronicle.Mcp own separate catalogs. Test discovery and direct invocation, including denied calls.
- **Arc MCP hosting** (C# only) - change operation exposure, endpoint admission or tool policy in Arc when the behavior is shared infrastructure, not in an individual product catalog; see Arc MCP in your language reference.
- **Documented examples** - a public example is a promise that the shown call works; keep it compiling against the current source.

## Checks

The default is the repository's own entry point from its commands concern, narrowed to the affected project or module.

- **Narrowest covering spec** - default to plain framework specs around the public behavior, not application scenarios. Use a scenario when changing the scenario engine or the runtime behavior the harness exists to exercise. Widen only when the change crosses into another package.
- **Repository-wide build with analyzers** - when warnings are errors and analyzers apply, build the way CI does; Chronicle's preflight does this for the whole solution but compiles specs without running them.
- **Solutions that cannot be tested as a whole** - run each spec project the way CI does (Specifications is one).
- **Several adapters, stores or hosts** - prove each one you touch over its real boundary; a core-only check does not establish adapter compatibility.
- **Generated or packaged surface** - verify a representative consumer at that boundary (a generated client, a contract test, a sample), not only the implementation project; a whole sample application's UI suite tests a different boundary than the package you changed.
- **Cross-language parity** - claim parity per area only with a passing executable check behind it; an unverified area is reported as unverified.
- **Integration on request** - where unit specs cannot prove the change (Chronicle's kernel core and storage), run the relevant integration namespace locally, then request CI integration with the repository's label; Chronicle's hot-core gate stays red until that run passes for the current head commit.
- **Removed specs** - delete a spec only together with its subject; Chronicle fails a pull request that removes a spec folder while the specified type remains unless it carries the `specs-removal-intended` label.
- **Generators and analyzers** - apply the authoring cost checks in the Analyzer cost section of `cratis-ci-pipeline-performance`.
- **Documentation** - run the repository's documentation gate and its snippet validation whenever documentation, snippets or the source they compile against changed.
- **Gates you did not run** - name every gate you could not run locally (for example Chronicle's wire, gRPC and grain compatibility workflows or Screenplay's corpus impact gate) in the report.

## Documentation and capability claims

- **Same change** - documentation for a caller-visible change ships in the same pull request, in the owning repository's `Documentation` folder and its navigation.
- **Shared multi-language pages** - Chronicle and Arc keep the shared explanation in one page and pull each language's code from snippets owned by that SDK's repository and compiled against it; Chronicle's shared pages contain no direct client-language code at all. Tab placement and snippet mechanics are in `cratis-engineering-docs-authoring` and `cratis-technical-examples`.
- **Absence claims** - never write "this SDK does not support X" in shared prose; keep that SDK's tab with an explicit unsupported snippet. Describing a different shape for the same capability is fine.
- **Capability and parity references** - change a row only when executable evidence changed, keep the stated boundary of every partial row, and name the evidence in a pull request comment, never in the description.
- **Unreleased capability** - do not document a package, API or capability as available until it is implemented and verified.
- **Public framework examples** - use explicitly synthetic names, identities and reserved URLs; Components forbids any material derived from a consuming product.

## Cross-repository impact

- **Sibling repositories are read-only** - never edit another repository to make your change pass; open an issue there.
- **Adapting repositories** - each gets an issue created with the change and linked from the pull request; for a Screenplay language change the AI corpus issue comes first and the pull request carries exactly one `ai-corpus:` label backed by that link or a stated reason.
- **Kernel contract changes** - the other-language clients receive the change through their regenerated contract packages; each SDK that must expose or adapt to it gets an issue in its repository.
- **Downstream proof** - when a consumer must prove the change before release, use `cratis-engineering-local-cross-repo-verification`.
- **Consumed version sets** - when a repository pins several Cratis products that must move together, follow its entry under Consuming platform releases in [the repository map](references/repositories.md) and move them as one set.
- **Reaching consumers** - a labeled merge to `main` is the normal release path. Follow `cratis-platform-prepare-release-pr` for manual dispatch and release-window exceptions; before publication, use the local cross-repository verification path for downstream proof.

## Report and hand off

Hand `cratis-platform-prepare-release-pr` the promise and caller impact, the compatibility decision for each affected surface, the migration for any break, every check run with its exact command and result, every check not run (including gates that run only in CI) and the issues opened in other repositories. Reviewer material - gates run and what was not verified - goes in a pull request comment, never in the description.
