<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/references/helper-runbook.md -->
# Local package helper runbook

## Contents

- 1. Stamp
- 2. Build and pack
- 3. Build an image when needed
- 4. Use in the consumer
- 5. Build and exercise the consumer
- 6. Check before commit or push
- 7. Restore
- 8. Clean
- Configuration and results

## 1. Stamp

```bash
stamp=$(bash "$local" stamp "$producer")
```

Format: `<next-patch>-local.<12-digit-UTC-minute>.g<sha7>`, based on the highest reachable
`vX.Y.Z` tag. Next-patch prereleases sort above the existing release. Hand-written low prerelease versions can violate transitive minimums and cause **NU1605**
downgrades. Confirm tags cover the consumer's released constraints. With no tag,
the helper warns and falls back to a base that must be checked before proceeding.
The `g` prefix keeps even an all-digit SHA nonnumeric in SemVer.
On a release branch whose intended base cannot be inferred from reachable tags, use `stamp --base-version "$base" "$producer"` (also with `--train`);
the strict SemVer core overrides tag discovery verbatim. Ensure it meets consumer minima.
Use the identical stamp for packages and images. A changed build needs a distinct
stamp; do not overwrite a cached version (the minute and commit determine it).

## 2. Build and pack

Run the producer's CI-equivalent build/specs first. NuGet packing builds in Release:

```bash
bash "$local" pack-nuget "$producer" "$stamp" path/to/producer.slnx
```

For npm, complete the repository build before
`bash "$local" pack-npm "$producer" "$stamp"`. Pass: nonzero package count and
exit `0`. Inspect package dependencies: every locally changed dependency ID must
resolve to the stamp, not a published fallback. Chronicle's mapped client solution filter includes the code-analysis package
project; use the mapped target instead of packing the project again. The package IDs a producer should ship are listed in
[dependency-map.tsv](../scripts/dependency-map.tsv); `closure CONSUMER=PATH PRODUCER=PATH...` prints
the stamp, every overlay, one `pack-*` command per pack row (with its `--property` arguments)
and one `verify-pack` for the whole package plan (see [Dependency map](dependency-map.md)).
Run the printed commands in order. A successful pack alone does not prove dependency closure;
`verify-pack` does. For an image-only plan, skip both package verification commands and
use the image check below. After successful packing, the helper atomically records package IDs,
producer worktree, branch and HEAD in `FEED/stamps/STAMP/record.json` (mode `0600`).
Pass `--task ID` to `pack-*` and `use-*`, or set `CRATIS_LOCAL_TASK`; without either,
the recorded task is null. IDs match `^[A-Za-z0-9][A-Za-z0-9._#:/-]{0,127}$` and
are JSON values, never paths. Prefer `owner/repo#number`.

## 3. Build an image when needed

Follow the [Chronicle kernel recipe](docker-images.md#chronicle-kernel) before this
quick build; it needs published binaries and Workbench `wwwroot`. From the producer root, for the selected architecture:

```bash
docker build -f Docker/DevelopmentSlim/Dockerfile \
  -t "cratis/chronicle:$stamp-development-slim" .
docker image inspect "cratis/chronicle:$stamp-development-slim"
```

Pass: build exits `0` and inspection shows the expected tag and architecture.
Never push these images. Testcontainers uses a local image when the selected tag
exists in its daemon; ensure the test process uses that same daemon.

## 4. Use in the consumer

```bash
bash "$local" use-nuget "$consumer" "$stamp" Cratis.Chronicle
# Source the absolute session/env path printed by use-nuget.
# For npm instead: bash "$local" use-npm "$consumer" "$stamp"
export CHRONICLE_KERNEL_VERSION="$stamp" # Studio integration specs, if used
```

Pass: the helper reports overridden IDs and restore resolves them to local
artifacts. To isolate NuGet downloads per worktree, set the optional
`NUGET_PACKAGES` export printed by `use-nuget` before restore and keep it set through
`clean`; see Versions and cache in the C# reference.
Follow any printed `--configfile` instruction. Run Yarn install after
`use-npm`; it adds file-tarball resolutions, not links to source folders.
Run the plan's `verify-assets` after each package restore or install.

For independent NuGet producer versions, explicitly opt in with
`verify-pack --composition FILE`, `use-nuget CONSUMER --composition FILE
[--pin-transitive]`, then `verify-assets CONSUMER --composition FILE`. See
Mixed-version compositions (opt-in) in the C# reference.
No producer is rebuilt; restore before changing a composition or an active stamp overlay.

## 5. Build and exercise the consumer

From the consumer root, with the printed NuGet environment sourced:

```bash
dotnet build path/to/consumer.slnx -c Release -warnaserror
./<integration-project-dir>/bin/Release/<TFM>/<AssemblyName> <runner-specific-filter>
```

Resolve the integration project's actual built spec entrypoint and filter syntax
from its test runner and repository workflow; without apphost use `dotnet <TargetPath.dll>`. Only VSTest uses `dotnet test <project> -c Release
--no-build --filter '<regression>'`. Keep the sourced local NuGet environment.
Substitute the repository's actual commands; for frontend fixes run build, lint,
specs and the previously broken UI action. Pass: the reproducing spec/action now
succeeds, at least one intended filtered spec actually ran, and the consumer's
required CI-equivalent gates pass. Zero matched tests is not proof. Studio's local
Debug builds skip analyzers; add `-p:StudioFullBuild=true` (or build Release) when
matching CI. On failure, restore as below before selecting a new overlay, then
change the producer and repeat with a distinct stamp. `use-npm` refuses an active
npm backup, even when the previous install or proof failed.

## 6. Check before commit or push

```bash
bash "$local" check "$consumer"
bash "$local" check "$producer"
```

Pass: exit `0`, reported file count, `0 leaks`. The scan examines added/changed
tracked lines against HEAD (or `--staged`) plus non-ignored untracked file contents.
It detects stamped local versions, the configured feed path, NuGet overlay/source
properties, package-version updates and local npm file/link/portal references.
It does not inspect committed history, ignored files, active shell variables or
all resolved dependencies. A clean diff can report zero files; it is not proof
that the overlay was inactive. Inspect actual resolution and restore explicitly.

## 7. Restore

```bash
bash "$local" restore "$consumer"
bash "$local" check "$consumer"
```

Run sourced overlays and image selectors in a dedicated shell so exiting that
shell restores the original environment. Otherwise restore the prior values of
all variables changed by the overlay, including `DirectoryPackagesPropsPath`,
`RestoreAdditionalProjectSources`, `CustomAfterMicrosoftCommonTargets`,
`_CratisLocalPreviousAfterMicrosoftCommonTargets`, and any image override. If
using a private cache, keep `NUGET_PACKAGES` through cleanup; then restore its prior value.

Pass: restoration exits `0`, local overlay files are removed and `check` reports
`0 leaks`. npm restore accepts overlay-only resolutions and local tarball lockfile
entries after Yarn install; unrelated edits are refused with backups retained.
Review conflicts and restore only overlay changes manually, then retry. Never
overwrite unrelated work. Reinstall released npm dependencies
and clear image/compose/Gradle selection too. Check the producer for codegen drift;
Workbench builds can regenerate tracked proxies. Prefer a throwaway worktree, or
use `git checkout -- <generated-path>` only after proving those edits are disposable
build output, not pre-existing work.

## 8. Clean

`list [--json] [--stamp STAMP]` is a lock-free, read-only inventory, including stamps
without a record. It shows producer ownership, task state, live/total consumers
and age, plus recorded state. Invalid records appear as `invalid` rows (JSON includes
`error`); listing continues and exits `1`. `use-*` records each consumer, including every
composition member stamp. `restore` restores overlays first, then updates only those
stamps' consumer entries; an invalid selected record warns with its path and exits `1`.
A registry-write failure after activation warns and exits `1`, keeping the overlay for restoration.

```bash
bash "$local" list
bash "$local" finish --task owner/repo#number
bash "$local" finish --task owner/repo#number --apply
```

`finish` is dry-run by default, marks task completion only, and succeeds with a message
if no record names the task and all records are valid. It warns and skips invalid records
without rewriting them, continues with valid matches, and exits `1` if any were skipped.
It never restores consumers or cleans packages automatically.

```bash
bash "$local" clean "$consumer" --stamp "$stamp"
# Review listed subjects and stop task-owned containers first.
bash "$local" clean "$consumer" --stamp "$stamp" --apply
```

`clean [CONSUMER]` previews all discoverable local subjects without deleting them.
`clean --stamp STAMP` validates only that stamp's record; default clean and `--all`
validate all selected records. An invalid selected record refuses cleanup (`2`).

Use `clean --expired` for retention-based cleanup, then add `--apply` after review.
It keeps unrecorded stamps, active compositions and live manifest/overlay references
(in registered sessions or recorded consumer worktrees). Otherwise, a stamp expires
when every non-null producing task is finished (at least one required), all recorded
consumers are gone (at least one required), or a real release at or above its base exists,
in that order. Offline evidence is NuGet `.nupkg.metadata` in the shared or registered
private caches; npm has no offline release check. `--online` opts into NuGet/npm
registry checks with a 10-second timeout; failures provide no evidence. Each stamp
prints `expired STAMP: REASON` or `kept STAMP: REASON`; kept stamps succeed (`0`).
`list --json` reports the same offline decision in `expiry:{expired,reasons,kept}`.
`--expired` cannot combine with `--stamp` or `--all`. It retains the same lock, fuse
and dry-run default. Applying also prunes gone consumers and missing session registrations.

Pass: expected subjects listed, then removed without force. Cleanup covers local
feed packages, NuGet version folders, discoverable Yarn cache entries, local image
tags, stamp record directories and registered sessions; unresolved npm backups block it. Missing Docker/Yarn
probes are reported as skipped cleanup, not proof those stores are empty. Default
fuse: 500 subjects; investigate an unexpectedly large list instead of raising it.
NuGet cleanup scans the active shared cache and every registered private cache.
It removes only recognized local/train version folders. Missing or mismatched
private-cache markers, symlinks and paths outside the consumer's Git directory
refuse the entire request. `restore` keeps private caches. After restoring overlays
and removing live stamps, use `clean "$consumer" --private-cache` to review whole-cache
removal, then add `--apply` to remove the marked cache and its session registration.
Prefer `--stamp` to `--all`. Cleanup refuses the entire request (exit `2`,
also in dry-run) for registered live overlay/manifest references; it reports kept
stamps and paths. Restore/remove references, then retry. This is not an ownership
registry; unregistered consumers need manual review. To retire a hand-rolled
`-local.N` feed, restore released pins/sources and switch to helper stamps; review
old artifacts separately because `clean` does not recognize them. See
Retire a hand-rolled feed in the C# reference.

## Configuration and results

The trusted shell config `${XDG_CONFIG_HOME:-$HOME/.config}/cratis/local-packages.env`
is sourced before defaults. Do not put credentials in it. Environment settings:

| Setting | Default / purpose |
| --- | --- |
| `CRATIS_LOCAL_FEED` | `${XDG_CACHE_HOME:-$HOME/.cache}/cratis/local-feed`; outside tracked files |
| `CRATIS_LOCAL_SESSION_DIR` | `<absolute-git-dir>/cratis-local`; per-worktree overlays/backups |
| `NUGET_PACKAGES` | `$HOME/.nuget/packages`; active cache scanned by `clean` |
| `CRATIS_LOCAL_TASK` | Optional task ID, convention `owner/repo#number`; `--task ID` on pack/use/finish overrides it |
| `CRATIS_LOCAL_PRIVATE_CACHE` | `0`; `1` opts `use-nuget` into a marked worktree cache, also available with `--private-cache` |
| `CRATIS_LOCAL_CLEAN_MAX` | `500`; cleanup subject fuse |
| `CRATIS_LOCAL_RUN` | Optional executable wrapper receiving `build <label> -- <command...>` |

If the environment has a build queue wrapper, set `CRATIS_LOCAL_RUN` to its absolute
executable path. The helper wraps pack steps only; run other heavy builds, image
builds and container specs through that environment's wrapper separately. No queue
wrapper is required by the corpus. Global `--dry-run` prints mutations while still
doing read-only discovery.

Helper exit codes: `0` success, `1` findings/failed operation, `2` cannot run or
invalid input. Neither `1` nor `2` is a pass. After script changes, execute
`bash "$local" --self-test`; pass requires printed passed/skipped counts and exit
`0`. Registry tests require node; npm overlay/restore tests use the inherited PATH. Real packing
is not exercised by this hermetic self-test. Report any unrun ecosystem checks.
