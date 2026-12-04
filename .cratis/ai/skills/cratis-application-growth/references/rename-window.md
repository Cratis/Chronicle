<!-- cratis-ai-managed: skills/cratis-application-growth/references/rename-window.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# The namespace rename window

After the structural moves, inventory stored and public identities. A namespace change can alter them. Prepare a repair only for persisted identifiers that will change and must survive; preserve or pin the rest.

## 1. Prepare the code

1. **Replace name keys first, in their own commit:** authorization or audience rules keyed on a namespace
   prefix become explicit markers (an attribute, an assembly-level marker, a policy); OpenAPI or filter
   registrations scoped to one namespace take an explicit list; build steps that strip or include files by
   path use one shared pattern. Add a spec that lists what each marker covers, so a later rename cannot
   widen access unnoticed.
2. **Pin what can be pinned:** event types without an explicit id keep theirs while the class name stays.
   Pin an observer id only when its stored state must survive and you will not repair it.
3. **Rename:** match the repository namespace convention, for example
   `<Company>.<Product>.<Project>.<folder path>`. Keep `AssemblyName` if stored names depend on it.
   If the prefix changes, adjust `SegmentsToSkipForRoute` and `CratisProxiesSegmentsToSkip` together
   to preserve convention-based routes. They must agree for generated proxies to call those routes;
   check the resulting server routes and generated paths.
4. **Regenerate** every proxy, then search specs, scripts, documentation and reverse-proxy rewrites for
   literal routes and compare each with the generated ones.
5. **Bindings:** interface/implementation pairs that no longer share a namespace need an explicit registration before convention binding if they relied on the same-namespace convention.

## 2. Build the repair

First check for a supported migration for the affected artifact. If one is unavailable, design a deployment-specific repair with the storage owner; a type rename is not a reason to edit kernel collections directly. Inventory these potential dependencies before the new application starts:

| Stored identity | Typical location |
| --- | --- |
| Reactor, reducer and projection ids, observer state, failed partitions, replay state | the event store's system and per-namespace collections |
| Read model identifiers and definitions | read-model definitions and materialized storage; verify effective collection names |
| Grain state type names | the Orleans storage |
| Job, job step and request type names | job storage |

This repair is for stored names only. If events, event type IDs or stored read-model shapes must change, plan that migration separately.

The repair is a script with:

- a **mapping** generated from the old and new type catalogs, not typed by hand;
- a **test** that every changed identity maps to its new value and that pinned ids are untouched;
- a **dry run** that prints counts per collection, and a fuse that refuses to write above an expected count;
- **idempotence**: a second run changes nothing (prove it against a planted database);
- credentials read from an environment variable, never from the command line.

## 3. Run the window

1. Obtain approval for the exact target, maintenance window and rollback plan. Publish the application without starting it against unrepaired storage.
2. Scale the application to zero, back up the affected collections, run the dry runs and compare their
   counts with the expected ones.
3. Have the authorized operator apply the reviewed repair and refresh any cached registrations as required by the deployment plan. Then start the new application.
4. Check: no observer registered under a new id from position zero, no identity-drift warnings, every
   screen loads, stored jobs resume.

Rollback is the backup plus the previous release; keep both until the checks pass.
