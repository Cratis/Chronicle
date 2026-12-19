<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/references/repositories.md -->
# Platform repository map

## Contents

- Using this map
- Core platform
- Model-first tools
- Consuming platform releases
- Shipped MCP servers

## Using this map

Each entry says what the repository owns, its entry check and the mechanisms specific to it. The repository's own project index and commands concern win over this map when they differ. Run commands from the repository root unless stated.

For Chronicle, Arc, Fundamentals, Components and cli documentation, run the product's `verify-markdown.sh` in its Documentation folder. For SDK repositories, use the Documentation gates in your language reference. For any other product, use its own CI documentation checks.

## Core platform

**Chronicle** - the event-sourcing kernel, its .NET client, ASP.NET Core and Aspire integrations, testing packages, code analysis, the workbench and the generated wire contracts.

- Entry check: `node .github/scripts/preflight.mjs` builds the whole solution in Release as CI's analyzer job does (warnings are errors, analyzers on). It compiles spec projects but runs none, so run the covering spec project, and integration specs as the contributor guide describes.
- Optional pre-push preflight: `git config core.hooksPath .githooks`.
- Derived wire services: declare the service on the kernel command or read-model artifact using the service constant. Build kernel Core to regenerate contract declarations, gRPC implementations and registrations; then rebuild Contracts to emit proto files and descriptor output. Core's build has already built Contracts as a dependency before it regenerates the declarations; stopping after Core can leave the wire output stale. Review both diffs against the intended contract, then verify a consumer and include the tracked generated files.
- Observer wire service (`Observers`): Core deliberately excludes it from derivation. Change the handwritten contract and matching gRPC implementation, then build Contracts for proto and descriptor output. Do not edit an Arc artifact expecting the generator to change this service.
- For either workflow, use ordinary builds, not packaging or design-time builds. Set `ForceCodeGeneration=true` when explicitly verifying regeneration despite incremental stamps. Leave `DisableGrpcContractGeneration` and `DisableProtoGeneration` unset when proving reproducibility; those switches skip the corresponding generation stage.
- Grain contracts: after changing a grain interface, grain class or a type a grain call carries, regenerate the grain contract manifest and payload snapshot as the contributor guide's grain-interfaces page describes, and read their diffs: only added lines plus a raised interface version is compatible. A stop-start release adds the exact sentence `Requires a stop-start deploy: this release cannot share a cluster with <previous release>.` to the Changed or Removed bullet describing the change, and a line naming the previous release and the reason to the grain compatibility waiver list.
- Stored-state migrations: a kernel patch is discovered at startup, applied once in version order and recorded; the contributor guide's version-patch page shows its shape.
- Integration: CI does not run the Docker integration suites on an ordinary push. Run the relevant namespace locally (Docker required), then apply the `run-integration` label; a change to the kernel core, concepts, storage runtimes or change infrastructure is hot core, runs every storage backend and keeps the hot-core gate red until that run passes for the current head. A new push restarts it while the label stays.
- Workbench: lint with `yarn lint:ci`; `yarn lint` auto-fixes and replaces the provenance header of every generated proxy. Verify Workbench behavior in a browser after signing in, because several views are fed by observable queries that only misbehave at runtime.
- Shared documentation pages are language-neutral; each client's code comes from that client repository's snippets, placed through the client-tabs component on `.mdx` pages. An absence claim in shared prose is counted and may only go down.
- Removing a spec folder while its type remains needs the `specs-removal-intended` label.

**Arc** - the CQRS framework for ASP.NET Core (commands, queries, validation, authorization, MCP exposure, optional Chronicle integration), TypeScript proxy generation and the JavaScript and React packages.

- Entry check: `dotnet build`, `dotnet test`; for JavaScript and React packages `yarn install && yarn build`.
- Generator diagnostics: declare every descriptor in the shared generator-diagnostics class (the Screenplay build compiles it too and fails on a rule declared only inside the generator), list it in the generator's unshipped analyzer release file, use the next free `ARC` number and add its code-analysis documentation page.
- An event-producing handler records an event or is rejected. Never declare a nullable event or return nothing to mean "nothing to do"; return a validation failure or reject earlier. Non-event commands have their own result contract; optional command operations are not subject to the event-or-rejection rule.
- The HTTP contract page is the language-neutral wire contract every Arc SDK implements; keep each implementation's capability reference aligned with its executable evidence.
- For Arc MCP framework changes, see Arc MCP in your language reference. Use the product server instead when changing its shipped tool behavior.

**Fundamentals** - concepts, serialization, dependency injection and type discovery for .NET and TypeScript.

- Entry check: `dotnet build`, `dotnet test`; for TypeScript packages `yarn install && yarn build`.

**Components** - the React UI library for forms, command dialogs and query-backed screens on Arc, with its Storybook.

- Entry check: `yarn install`, then `yarn ci`; Storybook preflight `yarn workspace @cratis/components.storybook ci:preflight`; both at once `bash .agents/scripts/run-components-ci.sh`.
- Public material uses only synthetic examples (for example `Sample User`, `Example Project`, `example.invalid` URLs); nothing may be derived from or name a consuming product.

**Specifications** - the specification packages for the supported .NET test frameworks, their code analysis and the `for_`/`when_`/`and_` vocabulary every Cratis repository writes specs in.

- Entry check: `dotnet build Specifications.sln --configuration Release`, then each spec project with `dotnet test Source/<Project>/<Project>.csproj --configuration Release --no-build`; the TUnit and runner spec projects run with `dotnet run --project ... --configuration Release --no-build`. The whole solution cannot be tested at once.
- The sample projects contain failing specs on purpose and are not part of the run.
- Assertions live in the core package and behave, with the same messages, in every framework package; the shared-resources surface is experimental and opt-in, so treat it as changeable.

**cli** - the `cratis` command-line tool: Chronicle server management over gRPC, projects from templates (`new`), project setup for AI tools (`init`), running and rendering Screenplay models, AI guidance installation (`ai`) and the machine-readable command descriptor (`llm-context`).

- Entry check: `dotnet build`, `dotnet test`.
- The source generator owns CLI registration and the `llm-context` descriptor. See CLI registration in your language reference for the full registration and descriptor catalog. Verify the generated help, descriptor, completions and dispatch at the changed boundary.

## Model-first tools

**Screenplay** - the Screenplay language: C# and TypeScript compilers, the semantic model, the MCP server, the CLI, the editor language service and the VS Code extension.

- Entry checks: use the affected .NET project or TypeScript workspace. Compiler and transport changes that cross the boundary require both lanes. Load its `screenplay-language-change` skill for the full regeneration and local verification sequence, including packaging and the sample CLI check.
- Grammar and diagnostics → .NET parser, AST and walker, binder and validations, canonical printing and exact-source round trip, import and folder merging, repairs, rename and dependency graph. Keep permanent diagnostics and mirror the grammar and diagnostics in the TypeScript compiler and Monaco language service; check VS Code through its extension boundary.
- Execution and transport → executable semantic model admission, reference evaluator and specification runner; update the AST schema, TypeScript mirrors, canonical corpus and conformance vectors where affected. Regenerate and inspect the vectors; do not patch them. Check Stage consumption if canonical model bytes or execution requirements change.
- Tooling → prove CLI and MCP inputs, schemas, descriptions and results, MCP app/board consumers, and contexts package guidance. Declare a compiler-accepted but unimplemented construct explicitly; don't let a tool imply it is executable. Use structured values in `.play` sources, not embedded JSON.
- Docs and samples → update the grammar, reference, diagnostics and runnable model examples in the same change. Record new language decisions and update spell lists when adding vocabulary. The corpus impact gate requires exactly one label: `ai-corpus: tracked` with a link to the corpus issue or pull request, or `ai-corpus: none` with a pull request comment line `Corpus impact: none - <reason>`. Add evidence before labeling; rerun the gate after correcting a comment.
- Handoffs: `cratis-screenplay-author-extension` for a consumer-defined language extension, `cratis-screenplay-edit-workspace` and `cratis-screenplay-accept-model` for authoring and checking a model, `cratis-screenplay-handoff-slice` for handing off modeled work. None replaces the language-change gate.

**Stage** - owns sandbox execution, modeled-specification verification and the shared render contracts. The renderer for the selected target owns target admission and emitted artifacts; an external target verifies its own generated code and source round trips. Screenplay owns source compilation and portable execution meaning; cli owns the render command, bundled target roster and managed artifact publication.

- Plan: compile the sources, check execution capability, then verify target admission, diagnostics, artifact bytes and digest, ownership, omissions and required removals. Planning is pure; success alone does not establish completeness or runnability. Check real generated code at its compile/runtime boundary when changing emission.
- Publish: run the target compatibility check against the actual destination before writing, at every scope for the Cratis target. Refuse every non-compatible result, including changed or unreadable event IDs and unsafe removals. Test scoped incompatibility, destination drift and read failures; apply required removals atomically with writes, respecting their expected hashes. A valid plan does not authorize overwriting user-owned files.
- Entry check: `dotnet build`, `dotnet test` for Stage, then the covering publisher spec in cli when changing that boundary. Use `cratis-stage-render-slice` for consuming the renderer and `cratis-stage-run-sandbox` for running a model; a sandbox success is not proof of published artifacts.

## Consuming platform releases

**Studio** - pins the Stage, Screenplay and Scene it runs, and they only work as **one set**. A mismatch shows as Preview validation errors on generated Screenplay, or as Play refusing a document Studio just generated.

- The Stage release is the anchor. Screenplay and Scene follow the versions in that Stage release's `Directory.Packages.props`, unless Studio already pins higher. A Scene or Screenplay newer than the latest Stage release waits for the Stage release that carries it.
- Families: Stage is the Stage NuGet packages, `StageImages.Version` (the Stage and spec-runner images Play and specification runs start) and `@cratis/stage.runtime` in the Verifier seed. Screenplay is the Screenplay NuGet packages and `@cratis/screenplay-language`. Scene is the Scene NuGet packages, every `@cratis/scene.*` in each frontend `package.json` with the root `resolutions` and aliases, the generated scene package catalog and `yarn.lock`. The AI corpus (`@cratis/ai`) is aligned too, but always to its newest release rather than to the Stage release.
- The Verifier seed's Screenplay and Scene pins follow what the Stage scaffold requires, so they may lag (Screenplay) or run ahead (Scene) of Studio's own pins. Never copy Studio's pins into the seed.
- Guard: `node scripts/version-alignment.mjs` runs in CI Guards and fails when a pin names another release than the rest of its family. The hourly Align Versions workflow runs it with `--latest` and when Studio is behind, moves the set and opens one alignment pull request once the moved set builds. The automation never lowers a pin; a deliberate higher pin is held and reported.
- Move the set by hand: `--matrix` to compare pins with what is published; `--apply`, then `yarn install` and `node scripts/generate-scene-package-catalog.mjs`; read the release notes of every Stage, Screenplay and Scene release in between; run the Previewing, Export, Play and VerifierSeed specifications and the frontend specs of Editor and EventModels; finish with `--latest` passing. Never bump one family on its own.

## Shipped MCP servers

- **Studio** owns the shipped `studio_` tools and the fallback command/query catalog. Change the named tool or catalog boundary, as appropriate; model edits delegated to Screenplay retain its proposal/apply contract. Check discovery and direct calls for the actual bearer scope and organization; prove that read-only callers cannot write and that changes stay in the selected organization. Use `cratis-studio-mcp-safety-guidance` for operating the tools, not as a substitute for server specs.
- **Direct** owns the shipped `direct_` capabilities. Declare a capability in the owning module's catalog and register its reviewed descriptor through `IMcpCapabilities`. Verify catalog conformance and real `tools/list`/`tools/call` for the authorized and unauthorized audience; cover scope, tenant, idempotent retries for writes, and any approval handoff. Prove the advertised schemas as well as execution.
- **Chronicle.Mcp** owns its inspection and mutation tools, not the Chronicle kernel. Annotate tools with `McpServerTool`; the catalog discovers them, and only explicit `ReadOnly = true` puts a tool in the read-only profile. Check discovery and direct invocation in both profiles. Verify that mutations require unexpired authorization bounds for the requested store, namespace and operation; a valid credential alone does not enable them. Use `cratis-chronicle-mcp-inspection` when consuming the inspection tools.
- Use `cratis-platform-deliver-slice` for ordinary Studio or Direct application work. If a shared Arc admission or Chronicle wire contract is at fault, change the upstream owner and verify the shipped server as a consumer.
