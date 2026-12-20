---
name: cratis-engineering-local-cross-repo-verification
description: Use when a downstream Cratis repository must prove an unreleased upstream fix, dependency feature, breaking change or release candidate against local packages, images or an AI corpus checkout before the producer ships. Not for checks within one repository (use cratis-engineering-ci-gates).
license: LICENSE
compatibility: Bash and git on macOS or Linux; Windows through WSL. Node for the stamp registry, plus the toolchains of the boundary under test.
---
<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Local cross-repository verification

## Contents

- How it works
- When to use it
- Prepare
- Default path
- Capability catalog
- Toolchains without helper support
- References

## How it works

A **producer** is the repository whose unreleased change is under test; a **consumer** is the
downstream repository that reproduces the problem. The proof is the consumer's own regression
check passing while it resolves the producer's locally built artifacts through its normal package
boundary, not through links to source folders.

The bundled helper, `scripts/cratis-local-packages.sh`, runs the mechanics:

- **Stamp.** Each local build gets one version: the next patch above the producer's highest
  reachable `vX.Y.Z` tag, as a prerelease naming the UTC minute and the commit
  (`X.Y.Z-local.<minute>.g<sha7>`). Use a distinct stamp for each build to avoid reusing cached
  artifacts. For several producers, a local stamp uses the last producer's commit; a train
  stamp (`X.Y.Z-train.g<sha7>`) names their combined committed state instead.
- **Feed.** Packs go to a folder feed outside tracked files. Each successful pack records
  the producer worktree, branch, HEAD, package IDs and optional task in a stamp registry.
- **Plan.** A dependency map of Cratis repositories lists each producer's pack targets, the
  package IDs it ships and the consumer manifests that pin it. From the names given, the helper
  derives one plan: which repositories to pack, in which order, and which IDs must exist at the
  stamp. Verification checks exactly that plan. A repository not named keeps its released version.
- **Overlay.** Consumer selection lives in a per-worktree session inside the Git directory, not
  in tracked files. The NuGet overlay is a central package management file that imports the
  consumer's own, activated by sourcing a printed environment file. The npm overlay adds tarball
  resolutions to `package.json` after backing up the manifest, lockfile and existing edits.
- **Images.** A producer image is built locally with the stamp in its tag, selected through the
  consumer's own image setting, and never pushed.
- **Leak check.** `check` scans changed tracked lines and untracked, non-ignored files for
  stamps, the feed path, overlay properties, package version overrides and local npm file,
  link or portal references.

Every helper command exits `0` on success, `1` on findings or a failed operation, and `2` when it
cannot run or the input is invalid. Neither `1` nor `2` is a pass.

## When to use it

Start before opening a producer pull request whose purpose is a consumer bug, rather than
publishing to find out. The same loop fits consumer-blocking fixes, dependency features,
breaking-change trials, a release candidate in its main consumer (a Specifications candidate in
Fundamentals), cross-repository bisects, build and test timing comparisons against lower-layer
main, and chained upgrades (Specifications → Fundamentals → Arc and Chronicle) without releasing
each hop.

Choose something else when:

- The change is trivial, an external consumer cannot use a local feed, or the behavior exists
  only in CI: publish a release or preview instead.
- The work stays within one repository: it needs its own regression specs, not an overlay
  (`cratis-engineering-ci-gates`).
- Several branches should ship as one release: use `cratis-engineering-release-trains`, then
  verify its downstream here with a train stamp.

For an unreleased AI corpus, the CLI can install the checkout directly; use the
[local corpus install proof](references/worked-examples.md#ai-corpus--cli-installation) instead
of packing it.

**Local verification replaces waiting, not shipping.** After the proof, release the producer
through its normal authorized workflow and bump the consumer to the released version. Stamps,
feeds, overlays and local images exist only on this machine, so they never reach a commit, a
pull request or production. A released pin update is ordinary dependency maintenance; use
`cratis-platform-prepare-release-pr` for the producer's pull request, `cratis-release-notes` for
announcements, and the `github-actions` rule for CI changes.

## Prepare

```bash
local=/absolute/path/to/skill/scripts/cratis-local-packages.sh
producer=/absolute/path/to/producer
consumer=/absolute/path/to/consumer
bash "$local" --help
```

- Execute the helper, not an improvised replacement. `--help` shows global usage even when
  passed after a command.
- Confirm the tools with `command -v`: bash, git and node always; dotnet for NuGet; npm and
  Yarn for npm packages; Docker for images.
- Check free disk space and preserve existing edits in both repositories. Use an isolated
  worktree when a build regenerates tracked output, so cleanup cannot destroy work.
- Read the consumer's CI workflow to name its build, regression spec and required gates.
- Build any local image for the architecture of the daemon that runs the consumer's tests.

## Default path

1. **Reproduce.** Run the consumer's regression check with released dependencies. Done when the
   named check fails for the reported reason.
2. **Plan.** Run `bash "$local" closure CONSUMER=PATH PRODUCER=PATH...` with absolute worktree
   paths and producers listed upstream first. For Arc → cli or Chronicle client packages,
   first use the scratch extension in the dependency map reference. Done when closure prints
   commands and exits `0`. On exit `2` no commands are printed; check the diagnostic. If it names
   a cycle, plan an overlay for only one producer in that cycle and use released packages for
   the others. See the [dependency map reference](references/dependency-map.md) for an example.
3. **Build and pack.** Run the printed stamp. If one producer consumes another, activate
   the upstream overlay and confirm the stamped dependencies in its restored assets before
   building and packing in that shell. Restore that overlay and exit the shell afterward.
   Run each producer's CI-equivalent build and specs before packing it. Require the plan's
   `verify-pack` to exit `0` after the last pack. Skip package packing and `verify-pack` on
   an image-only plan.
4. **Select and verify.** For each package edge into the consumer, run the printed overlay.
   For NuGet, source the printed environment file in a dedicated consumer shell and restore
   with any printed `--configfile`; for npm, run Yarn install in the selected project. Require every
   printed `verify-assets` to exit `0`. For each image edge, build and select the stamped image
   as the Docker images reference describes and confirm the test uses that image. An image-only
   plan has no package overlay or `verify-assets` step.
5. **Prove.** In the same consumer shell, run the reproducer and required gates. Done when they
   pass and the intended tests actually ran. On failure, restore the consumer before retrying
   (`use-npm` refuses a second active overlay); clear exported and image selections and
   reinstall the restored npm dependency graph in the selected project. Fix the producer and
   repeat from step 3 with a distinct stamp. If it repeats, wait until the next UTC minute.
6. **Clean up.** Run `check` on both repositories. Restore the package overlays and clear
   local selections as in step 5, then run `check` again. Review `clean CONSUMER --stamp STAMP`
   before repeating it with `--apply`. Done when `check` reports `0 leaks` and the reviewed
   subjects are gone.
7. **Ship.** Release the producer first, bump the consumer to the released version, and rerun
   its gates with the released pins.

## Capability catalog

Every helper command and option, with when to use it. Run commands as `bash "$local" ...`.

**Plan**

- `closure [--train] CONSUMER=PATH PRODUCER=PATH...`: read-only; prints every command of the
  chain in order, including checks for planned package edges and a manual image step for image
  edges; warns if a producer reaches the consumer through an unnamed repository. The default entry.
- `plan CONSUMER PRODUCER...`: read-only; prints only the plan rows (pack, overlay, consume) by
  repository name, to inspect what a closure will pack and check. Like `closure`, it prints
  nothing and exits `2` for an invalid plan.
- `--map FILE` on `closure`, `plan`, `verify-pack` and `verify-assets`, or `CRATIS_LOCAL_MAP`:
  a scratch copy of the dependency map, when a producer, its package IDs or an edge is missing.

**Stamp**

- `stamp PRODUCER...`: prints the local stamp. With several producers the highest next patch
  wins, so one stamp serves a whole chain; generate it once and reuse the string.
- `stamp --train PRODUCER...`: prints the train stamp of one combined producer state, in any
  producer order. Only for verifying against a release train.
- `--base-version X.Y.Z` on `stamp`: overrides the tag-derived base when reachable tags cannot
  give the intended one, such as on a release branch; it must still meet consumer minimums.

**Pack and verify the feed**

- `pack-nuget PRODUCER STAMP [--property NAME=VALUE]... PROJECT-OR-SLN...`: Release-packs each
  target into the feed. Each `--property` becomes one `-p:` argument of that command only; never
  export pack properties as environment variables.
- `pack-npm PRODUCER STAMP`: after a completed repository build, versions every non-private
  workspace temporarily, packs it without lifecycle scripts as the publish workflow does, and
  restores the manifests even on failure. Requires Yarn.
- `verify-pack STAMP --consumer C --producer P... [--json]`: once, after the last pack; every
  planned package exists at exactly the stamp and every planned NuGet dependency points at it.
  Exits `2` for an image-only plan.
- `verify-pack STAMP NAME... [--ecosystem nuget|npm] [--json]`: weaker check of the named
  repositories' mapped IDs, only when no plan applies.

**Overlay and verify the consumer**

- `use-nuget CONSUMER STAMP [PACKAGE-ID...]`: overlays every stamped ID in the feed, or only
  those listed, for a consumer with central package management. Prints the environment file to
  source and, with package source mapping, the `--configfile` restore needs.
- `--pin-transitive` on `use-nuget`: forces transitive pinning on, so stamped IDs the consumer
  does not pin directly still apply; it can raise minimum-version errors.
- `--private-cache` on `use-nuget`, or `CRATIS_LOCAL_PRIVATE_CACHE=1`: isolates NuGet downloads
  in a marked cache inside the worktree's Git directory; keep the printed `NUGET_PACKAGES` set
  until `clean`.
- `use-npm CONSUMER STAMP [--dir REL]`: adds tarball resolutions for every stamped feed package;
  run Yarn install afterward. `--dir` names a Yarn project in a subdirectory. One npm overlay
  per session.
- `verify-assets CONSUMER-PATH STAMP --consumer C --producer P... [--npm] [--dir REL] [--json]`:
  after restore, nothing planned resolved at another version and no producer the consumer uses
  is left unconsumed. NuGet reads restore assets; `--npm` reads installed packages.
- `verify-assets CONSUMER-PATH STAMP [--npm] [--dir REL] [--json]`: weaker form without a plan;
  every stamped package the consumer resolves is at the stamp.
- Consumer without central package management: no helper overlay; restore an untracked project
  copy with explicit versions, passing the feed's NuGet folder together with the normal sources.
- `verify-pack --composition FILE [--json]`: checks a mixed-version NuGet closure of producers
  already packed under different stamps; declares every artifact explicitly and rebuilds nothing.
- `use-nuget CONSUMER --composition FILE`: activates a checked mixed-version closure; restore
  before changing the composition or switching overlay modes. Supports the same task, transitive
  pinning and private-cache options as the single-stamp form.
- `verify-assets CONSUMER-PATH --composition FILE [--json]`: checks restored dependencies against
  the composition, including native NuGet dependency-range validation.
- Producer image: no helper command. Build it with the stamp in its tag, select it through the
  consumer's image setting, inspect the tag, and never push it.

**Safety, inventory and cleanup**

- `check REPO [--staged]`: leak scan before every commit or push, on both repositories;
  `--staged` scans staged instead of all changed tracked lines. A clean result does not prove
  the overlay was inactive.
- `restore CONSUMER`: removes the NuGet overlay and restores npm backups when only overlay
  changes are present, then runs `check`. Refuses unrelated edits and keeps the backups; cannot
  reset variables in the calling shell.
- `list [--json] [--stamp STAMP]`: read-only inventory of feed artifacts and stamp records with
  producer, task state, consumers and age.
- `--task ID` on `pack-*`, `use-*` and `finish`, or `CRATIS_LOCAL_TASK`: records which task
  produced or consumed a stamp, by convention `owner/repo#number`.
- `finish --task ID [--apply]`: previews, then marks the task finished so expiry can retire its
  stamps; it never restores or removes anything.
- `clean [CONSUMER]`: unscoped inventory preview; omit `--apply` when surveying all local subjects.
- `clean [CONSUMER] --stamp STAMP [--apply]`: lists, then removes, one stamp's feed packages,
  cache folders, Yarn cache entries, image tags and record. Refuses a stamp a live overlay uses.
- `clean --expired [--online] [--apply]`: retention cleanup of stamps whose tasks finished,
  whose consumers are gone, or that a release superseded; `--online` adds registry checks.
- `clean --all [--apply]`: every local subject; prefer `--stamp`.
- `clean CONSUMER --private-cache [--apply]`: removes the consumer's private NuGet cache after
  `restore`, once no live stamp remains.
- `--dir REL` on `clean`: follows an npm overlay in a subdirectory.

**Global options and configuration**

- `-h` / `--help`: prints global usage, including when passed after a command.
- `--dry-run` before the command: prints mutations instead of executing them.
- `--self-test`: after changing the helper; hermetic, so it does not exercise real packing.
- `${XDG_CONFIG_HOME:-$HOME/.config}/cratis/local-packages.env`: trusted shell code sourced
  before defaults; never put secrets in it.
- `CRATIS_LOCAL_FEED`: feed location; on an ephemeral agent host, an absolute ignored workspace
  path kept until the consumer is restored.
- `CRATIS_LOCAL_SESSION_DIR`: session location, one per consumer checkout; never share one
  between consumers.
- `NUGET_PACKAGES`: the shared NuGet cache that `clean` scans.
- `CRATIS_LOCAL_CLEAN_MAX`: cleanup fuse; investigate an unexpectedly large list instead of
  raising it.
- `CRATIS_LOCAL_RUN`: executable that receives `build LABEL -- COMMAND...` for each pack step on
  a host with a build queue.

## Toolchains without helper support

The helper packs, verifies and overlays NuGet and npm packages only. For Go, JVM (Gradle or
Maven) and Mix boundaries, substitute the producer through the toolchain's own mechanism, kept
untracked or in a disposable consumer copy: a Go workspace file outside both repositories, a
publication to the local Maven repository under the stamp version, or a Mix path dependency.
The helper's `stamp`, `check` and `clean --stamp` (for image tags) still apply. Confirm the
resolved module location or version before trusting a green run. A source-level substitution
proves source integration, not the published archive. `check` sees stamps but not workspaces or
path dependencies, so inspect manifests, lockfiles and untracked files before commit or push,
and rerun the gates with the substitution removed.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

## References

- Read [the helper runbook](references/helper-runbook.md) for exact commands, pass signals,
  configuration, cleanup and safe recovery.
- Read [the dependency map](references/dependency-map.md) when planning fails, a repository or
  package ID is missing, or a chain crosses the Arc and Chronicle cycle.
- Read [Docker images](references/docker-images.md) when building a Chronicle kernel image or
  selecting one in a consumer.
- Read [train mode](references/train-mode.md) when verifying against a local release train.
- Read [worked examples](references/worked-examples.md) for the common chains, including
  Chronicle kernel → Studio, Fundamentals → Arc → Chronicle, Components → Studio, Chronicle
  clients → Direct, Screenplay → Stage and Studio, and a Specifications candidate → Fundamentals.
- Read [other environments](references/other-environments.md) on another developer machine or
  an agent host.
- Read `scripts/npm-restore-check.cjs` only to inspect the read-only guard `restore` runs when
  npm files differ from the saved overlay.
