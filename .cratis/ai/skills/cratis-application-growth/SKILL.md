---
name: cratis-application-growth
description: Use when restructuring a Cratis application, moving or renaming vertical slices, splitting modules into projects or services, or untangling shared code without breaking persisted state, integrations or clients. Do not use to build a slice (use `cratis-platform-deliver-slice`), evolve an event contract (use `cratis-chronicle-evolve-event`), or render a model (use `cratis-stage-render-slice`).
---
<!-- cratis-ai-managed: skills/cratis-application-growth/SKILL.md -->

# Growing a Cratis application

## Contents

- What changes when code moves
- When to restructure
- Default path
- Capability catalog
- Rules

Names in this skill are illustrative.

## What changes when code moves

Keep whole vertical slices together in module → feature → slice order. A file move can change inferred SDK metadata even without a source rename. Inventory these surfaces separately:

- **Event type ID and generation** select the stored contract and history. Registering a new ID does not move old events.
- **Observer ID and store, namespace and sequence** identify progress. A new observer can catch up from the start; reactor effects can run again. An abandoned reactor or reducer can remain disconnected.
- **Read-model identifier** identifies the registered model definition. It is not the observer ID or physical destination.
- **Sink and container** identify where rows are written. An unchanged container can hold state from an old writer; a changed container can be empty even with an unchanged observer ID.
- **Endpoint identity, HTTP route, slice location and proxy output/imports** are distinct contracts. Check each, including observable subscriptions and validation routes.
- **Discovery and DI** determine whether newly relocated artifacts and their dependencies are found and activated. Check the running host, not only compilation.

Full-set registration can retire projections missing from a complete declaration set for its owner: it stops observation across namespaces and deletes definitions, jobs and failed partitions, not container rows. Partial registration does not retire projections. A successor projection targeting the same container can receive a replay recommendation; that is not a replay, a data migration, or a successor reducer rebuild. Plan and verify the rebuild when changing model identity or writer, including indexes and readers, even if the container is unchanged.

## When to restructure

Grow in stages and move only when a stage's pain is real (see [growth stages](references/stages.md)):

1. Feature/slice folders in one backend project and frontend package — start here for one capability.
2. Module folders with clear ownership; keep peer implementations private.
3. Separate module projects/packages in one host when build, ownership or access boundaries justify it.
4. Publish owner contracts at the first cross-module dependency, even if projects are not split yet: an owner-defined in-process service interface, bound through the host's dependency injection, for same-host requests and public events for notifications. Never read another module's read models or internal sequences.

Extract a separate service and event store only when independent deployment, scaling or ownership pays for the boundary. Replace in-process dependencies with explicit service APIs for requests and outbox → inbox publication for notifications. Read [service extraction and delivery handoffs](references/service-and-delivery.md) before splitting a service or moving modeled/generated work.

Prefer folders over projects and projects over services. Replace blocking dependencies before a split; see [move and untangle](references/move-and-untangle.md).

## Default path

1. **Decide.** Record the stage, its promotion signal, the target modules and each project's destination. Keep the existing layout without a promotion signal. Review accepted architecture decisions; supersede any that conflict before moving.
2. **Guard.** Add [architecture gates](references/stages.md) to the normal spec pass. Baseline existing violations per gate, fail on increases and shrink successful baselines. Plant and revert violations to prove the gates detect them. Inventory stored registrations and compare them with client declarations and actual routes/proxies; see [inventory and operational handoffs](references/service-and-delivery.md).
3. **Move paths only** using [move and untangle](references/move-and-untangle.md). Keep logical namespaces, persisted names and assemblies; configure discovery and explicit bindings where necessary. If a dependency blocks the move, replace it separately first. Build, run specs and gates, and compare the inventory after each move; a path-derived change must be addressed, not ignored.
4. **Rename only if needed, separately.** Pin names that can be pinned to their existing values and verify the pins alone. If an identifier cannot be preserved, plan its rebuild/migration and rollback; do not confuse that with a container pin. Read [rename and compatibility paths](references/rename-window.md) to choose between a compatible rollout and an offline repair.
5. **Verify end to end.** Run the affected builds, specs and architecture gates. Boot the real host and prove registration succeeded, positions resume rather than reset unless intended, events replay and side effects remain safe, models and indexes are current, and intended callers can use the routes, regenerated proxies and screens. Test authorization on both public and private listeners when grouped endpoints are involved. Report any unrun checks before removing compatibility paths or orphans.

## Capability catalog

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

### Identity pinning (see Identity pinning)

- Pin an event type ID before changing a name that could change its derivation; history stays under that ID.
- Register the existing event type generation with its ID; evolve the schema through `cratis-chronicle-evolve-event`, not as a namespace refactor.
- Mark a tombstone only for intended deletion semantics, not to retire a class name.
- Pin the reactor ID; preserve store, namespace and sequence as well if progress and delivery receipts must keep matching.
- Select the reactor sequence explicitly when inference would bind the wrong input; changing the sequence changes positions and receipt identity.
- Use once-only handlers for effects that should not be repeated during replay; compensate for external duplicates separately. This does not preserve progress through a rename.
- Start at tail only for a new observer that should ignore historical events, never as a rename repair.
- Keep a reactor effect epoch unchanged for retries and ordinary replay; change it only to deliberately permit new returned-event appends for the same input (C#).
- Pin the reducer ID; preserve progress scope separately from the model registration, activation and sink.
- Keep active reducer maintenance for materialized views. Where passive reads are supported, deliberately choose on-demand reconstruction only for a suitable by-key model.
- Pin the projection ID to preserve observer identity, not to bypass definition evolution, retirement planning or replay.
- Automatic definition evolution starts necessary replays of changed maintained definitions, but recommends replay instead for global projections; verify completion before relying on rebuilt state.
- Partial-only evolution applies safe partial reducer replays and recommends full rebuilds for approval. Historical additions to projections need full replay.
- Manual evolution recommends needed replays rather than starting them. Use it when rebuilds need operational scheduling; changes still take effect for newly consumed events.
- Preserve the read-model identifier where the SDK allows; otherwise keep the model type identity or plan a successor.
- Pin the container only to preserve the physical destination; verify the host's readers and sink use the same naming.
- Change a registered model's container via an explicit definition update, coordinating writers/readers. Ordinary registration, even for a different model generation, refuses a container mismatch for the same model identifier. The update moves no rows; migrate or rebuild data separately before switching reads.
- Declare the producer store for contracts consumed across stores; check local versus remote sequence selection in your SDK.
- Declare private facts for the log and public contracts for the outbox; the kernel refuses the opposite declared visibility at those destinations.
- Choose a custom publication sequence only when the outbox is not the intended destination. The event log is not a publish target; registration or origin metadata alone does not publish anything.

### Naming policy (see Naming policy)

- SDK default naming policy: inventory the effective container and leave the policy unchanged during a move.
- A custom policy chooses the container to match a storage reader; it is not a model ID override.
- Pluralizing policy (C#) uses simple type names and pluralizes container names; keep it for unambiguous names.
- Camel-case policy (C#) matches camel-cased stored properties and containers; choose it when integrating with that storage convention.
- Namespaced policy (C#) qualifies containers to avoid short-name collisions; omit technical prefixes and set separators/casing to match the chosen storage convention.
- Disable pluralization (C#) to match a singular container naming scheme. Use a planned migration rather than switching these policies on existing data during a move.

### Identity drift detection (see Identity drift)

- Discovery report or explicit catalog: check what the host actually declared before and after the move.
- Warn on drift to record findings without intentionally stopping registration.
- Fail on drift in staging/CI to catch warning-level findings before production; consult the SDK for unavailable-snapshot behavior.
- Ignore drift only if a separate check covers identity continuity; it skips the heuristic.
- Read registration outcomes and drift findings; a heuristic can miss changes or flag live declarations and is not proof of identity continuity. Compare inventory and actual catch-up/stored state.

### Orphan observers (CLI / Workbench)

- List observers and compare stored ids with declared ids - after every move.
- Diagnose before removal; a still-subscribed projection can be abandoned, but a live client declaration blocks removal. Running or subscribed reactors/reducers must be stopped and unsubscribed everywhere.
- Remove only a confirmed orphan by stored ID and sequence. Removal deletes store-wide bookkeeping across namespaces, not model data; later registration starts over. Use replay instead to rewind a retained observer.

### Slice location, routes and proxies (see Slice location and routes)

- Slice namespace root - strip a fixed namespace prefix when deriving module/feature/slice; can be declared several times per project.
- Slice namespace segments to skip - strip a number of leading namespace segments instead.
- Route prefix configures the public base of generated HTTP paths, not the slice root.
- Route segments to skip remove leading namespace segments from HTTP routes; align route generation on both sides.
- Command name suffix controls whether convention paths end with the command name; same-namespace peers can force omitted names back.
- Query name suffix controls whether convention paths end with the query name; test neighboring routes after adding or moving a query.
- Explicit command/query path keeps an HTTP URL stable when conventions change; check validation routes and subscription identities separately.
- Endpoint-group assignment selects local ports; bind a separate private listener and enforce access independently. Group membership is not authorization (C#).
- Group route prefix (C#) changes only that group's generated paths; align the group's proxies.
- Serve default endpoints on group ports (C#) only for private consumers that also need default endpoints.
- Generate proxies for a selected group (C#) when shipping separately scoped public and private clients.
- Proxy segments to skip and proxy namespace roots - control generated frontend folder layout so a module move does or does not move proxy files.
- Proxy namespace exclusions - keep internal namespaces out of generated proxies.
- Proxy library mode - generate models from a shared library without endpoint proxies; use when extracting shared models into their own project.
- Assembly-to-package mapping - import models from an existing frontend package instead of regenerating them; use when an extracted module ships its own package.
- Structure introspection inspects discoverable module/feature/slice registration (C#); keep access controlled.
- Discovery catalog switch unmaps inspection endpoints where they are not needed.
- Identity discovery switch (C#) independently unmaps user, tenant and identity-schema catalogs.
- Authentication requirement protects discovered metadata; require it explicitly if the environment default is too permissive.
- Allowed roles (C#) narrow catalog access to specific authenticated operators when authentication alone is too broad.

### Discovery and opt-in (see Discovery)

- Artifacts require opt-in (per project) - only explicitly included artifacts from that project are exposed; use for a shared project that must not leak endpoints.
- Exclude a type from catalog discovery where supported; hiding metadata is not unmapping or authorization.
- Explicit artifact registration - register projections, read models or reactors explicitly when they live where discovery does not look.
- Include extra package prefixes in discovery - when artifacts move into packages outside the default prefix.
- For build-time discovery, keep the generator wired in each artifact project and ensure the host loads the produced module.

### Dependency injection (see Dependency injection)

- Convention binding - use only when the SDK's discovery and name/scope rules fit; use explicit composition for dependencies on published contracts.
- Ignore convention - exclude an implementation from convention binding.
- Self binding - concrete types resolvable without registration.
- Explicit lifetime markers - singleton or scoped when the default lifetime is wrong.

### Modeled and delivered applications

- Screenplay: propose a semantic move or rename to repair references and preserve identity; expand layout separately to place files.
- Studio: reconcile a moved/renamed build order against accepted output by stable slice ID, not by display name or path.
- Direct: stage cross-repository work behind evidence that the prerequisite actually landed.
- Stage: require publication compatibility, check managed output for stale or unsafe files, and verify the result before deploying it. Keep handwritten changes at supported customization points.
- Arc MCP: keep explicit public tool names stable when the owning operation moves; verify discovery, access and calls afterward (C#).

## Rules

- Pin to verified stored values before the rename, not to friendlier names.
- Never read another module's read models or internal sequences; use owner-published same-host request contracts or events as appropriate.
- Keep tenant segregation within each service's event store; do not use tenant namespaces as service boundaries.
- Do not remove an observer to repair a rename. Restore its old identity if still intended; address unexpected writes before resuming.
- Do not change naming policies for existing data as part of an unrelated move.
