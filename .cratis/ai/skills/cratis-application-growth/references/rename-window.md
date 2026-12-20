<!-- cratis-ai-managed: skills/cratis-application-growth/references/rename-window.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Renames, compatibility and offline repair

Rename in a separate change after the path-only moves. Inventory stored and public identities; keep them stable unless the change has its own migration plan. An offline window does not make both names work. Choose a compatibility rollout if old and new callers overlap; use an offline window only for an approved, non-overlapping cutover that needs a stored-identity repair.

## 1. Prepare the code

1. **Replace name keys first, in their own commit:** authorization or audience rules keyed on a namespace
   prefix become explicit markers (an attribute, an assembly-level marker, a policy); OpenAPI or filter
   registrations scoped to one namespace take an explicit list; build steps that strip or include files by
   path use one shared pattern. Add a spec that lists what each marker covers, so a later rename cannot
   widen access unnoticed.
2. **Pin what can be pinned:** match current event contract IDs and generations, observer IDs and sequence scopes, read-model identifiers where possible, and containers separately. Prove the pins do not change registration before moving names. Keep the reactor effect epoch and receipt inputs unchanged for ordinary replays.
3. **Rename:** match the repository's namespace convention. Keep the assembly identity if stored names depend on it. If the HTTP URL must stay stable, use an explicit path, or align server and proxy route options and check their actual output (including name-suffix collisions). Configure slice metadata and proxy import folders independently of the route.
4. **Regenerate** every proxy, then search specs, scripts, documentation and reverse-proxy rewrites for
   literal routes and compare each with the generated ones.
5. **Bindings:** interface/implementation pairs that no longer share a namespace need an explicit registration before convention binding if they relied on the same-namespace convention.

## 2. Keep both caller contracts live when needed

- Keep one generated endpoint on the established explicit path while changing implementation names. If both URLs are required, add a narrowly scoped ingress rewrite to the same endpoint or intentionally map a compatibility endpoint to the same operation. Match methods, validation, authentication, authorization and listener restrictions; verify both paths with old and new clients. An HTTP rewrite does not alias observable query subscription identities: keep those stable or upgrade subscription clients explicitly.
- Keep the old proxy package entry point by re-exporting from the new package where API shapes are unchanged. Do not generate two competing copies. Exercise the old and new import paths against the deployed server, then retire the compatibility export after consumers migrate.
- Preserve the same event ID/generation and the same observer ID/sequence while changing code names. Do not deploy two declarations with the same stored identity as aliases. For actual event-contract evolution, use the supported generations and migrations (`cratis-chronicle-evolve-event`). For a parallel model rollout, put a separately identified successor on a separate container, replay/rebuild it and compare results before switching reads; never let two writers build competing models in the live container.

## 3. Prepare a repair only for an offline cutover

First check for a supported migration for the affected artifact. If one is unavailable, design a deployment-specific repair with the storage owner; a type rename is not a reason to edit kernel collections directly. Inventory these potential dependencies before the new application starts:

| Stored identity | Typical location |
| --- | --- |
| Reactor, reducer and projection ids, observer state, failed partitions, replay state | the event store's system and per-namespace collections |
| Read model identifiers and definitions | read-model definitions and materialized storage; verify effective collection names |

This repair is for stored names only. If events, event type IDs or stored read-model shapes must change, plan that migration separately.

The repair is a script with:

- a **mapping** generated from the old and new type catalogs, not typed by hand;
- a **test** that every changed identity maps to its new value and that pinned ids are untouched;
- a **dry run** that prints counts per collection, and a fuse that refuses to write above an expected count;
- **idempotence**: a second run changes nothing (prove it against a planted database);
- credentials read from an environment variable, never from the command line.

## 4. Run the offline window

1. Obtain approval for the exact target, maintenance window and rollback plan. Publish the application without starting it against unrepaired storage.
2. Scale the application to zero, back up the affected collections, run the dry runs and compare their
   counts with the expected ones.
3. Have the authorized operator apply the reviewed repair and refresh any cached registrations as required by the deployment plan. The event-store kernel, not only the application, can retain pre-repair registrations: identify which kernel nodes cache the affected ones and document the supported refresh. If the approved plan requires a kernel restart, do it and verify registration before starting the new application. Then start the new application.
4. Check registration outcomes and compare IDs and positions with the approved mapping. No unexpected observer starts from zero or repeats effects. Confirm read-model rebuild/routing if applicable and test routes and every screen.

Rollback is the backup plus the previous release; keep both until the checks pass.
