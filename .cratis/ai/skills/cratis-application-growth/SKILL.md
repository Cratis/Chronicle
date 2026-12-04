---
name: cratis-application-growth
description: Use when a Cratis application’s source tree must grow from one project into modules or module projects, untangle a catch-all project, rename namespaces after moves, or decide whether a new application starts modular. Not for verifying communication between separately deployed services (use cratis-platform-verify-service-handoff).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-application-growth/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Grow an application's anatomy

Keep each slice together throughout the move. Preserve stored identities until the separate rename window.

For an existing application, **decide, guard, move, untangle, rename if needed, and verify**. Finish each phase before the next so a failed gate identifies the change that caused it.

## 1. Decide

1. Name the current stage and the signal that justifies the next, using the [stage guide](references/stages.md#stages-and-promotion). No signal, no move.
2. **Choose a modular start when** a new application already meets a stage 2 or 3 signal; otherwise start with one backend project and one frontend package.
3. Read the accepted decision records that describe the current structure. If the target contradicts one,
   write the superseding record first; a record binds until then. See
   `cratis-engineering-decision-record` (in the `cratis/engineering/core` profile).
4. Write down the target: the modules, the platform projects (each with one stated purpose), and
   where every existing project goes.

Done when: the target is written and no accepted record contradicts it.

## 2. Guard before moving

1. Add the [architecture gates](references/stages.md#architecture-gates) as specs in a project of their own.
2. Commit current violation counts as baselines. Fail on an increase and shrink the baseline in the same change that removes a violation.

Done when: the gates run in the normal spec pass and fail on a planted violation (add one grant, see red, remove it).

## 3. Move, and only move

Keep namespaces and assembly names while moving. A path-only move leaves name-based identities intact; changing the namespace can change them. Inventory [affected identities](references/stages.md#what-a-rename-changes-in-net), then see the [rename window](references/rename-window.md).

Follow the [path-only move steps](references/move-and-untangle.md#path-only-moves) for the selected stage. If a move cannot compile without a new cross-module dependency, replace that dependency first.

Done when: build, specs and gates pass and every baseline is equal or smaller.

## 4. Untangle

Replace each upward or sideways dependency using the [dependency guide](references/move-and-untangle.md#replace-a-dependency). Use it also when dissolving a catch-all project or troubleshooting cutover.

**Before retiring a project that owns persisted events**, preserve the types and their replay path. If registrations or stored events need to change, plan that migration separately with `cratis-chronicle-evolve-event` (in `cratis/chronicle`).

Done when: the seam baseline and the module-reference baseline reach zero.

## 5. Rename window

**Choose a separate rename rollout when** namespaces must change. Align with the repository namespace convention after the moves; preserve stored and public identities or plan their transition. Read [references/rename-window.md](references/rename-window.md) before starting it.

Done when: the namespace allowlist is empty or every remaining exception has an owner, and any required repair has passed its dry run and tests.

## 6. Verify

Run one phase at a time, each exiting 0 (use the repository's script names):

```bash
dotnet build
dotnet test
yarn tsc --noEmit
yarn lint
```

Then boot the host and drive it end to end (integration specs over HTTP, then a walk of every screen).
Unit specs construct types directly; they do not see DI registration order, routes, generated proxies or
name-scoped filters, which is where structural changes break. Say which phases were not run.

The host composes modules; platform code knows none. For example, Billing owns invoicing; Orders consumes Billing.Contracts, not Billing implementation files through a compile include. Before moving namespaces, inventory persisted observer and model IDs; preserve identity or plan a verified migration before rollout.
