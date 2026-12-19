<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/references/worked-examples.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Worked examples

## Contents

- Chronicle kernel → Studio integration specs
- Fundamentals → Arc (NuGet)
- Components → Studio frontend (npm)
- Chronicle clients → Direct (NuGet)
- Screenplay → Stage and Studio (NuGet and npm)
- Arc → Chronicle (NuGet)
- Fundamentals → Arc → Chronicle under one stamp
- Specifications candidate → Fundamentals generator specs
- AI corpus → CLI installation

Paths and variables in these recipes are illustrative. Use absolute checkout paths
and the entry point's `local` helper variable. Substitute the actual regression
filters and CI commands; stop on a failed step. Apply the helper runbook’s
check/restore/cleanup sequence to both repositories.


## Chronicle kernel → Studio integration specs

1. Reproduce Studio's integration bug against its released client/kernel. Record
   the regression filter and inspect Studio's CI build/test commands.
2. Follow the helper’s closure plan for Chronicle → Studio and execute the
   printed stamp assignment. The mapped client filter includes the
   code-analysis package project. Require `verify-pack` to pass before using
   those client packages in Studio. The helper prints `STAMP`; bridge it with
   `stamp=${STAMP:?execute the closure stamp command first}` and use that one
   value for every pack, the image tag and `CHRONICLE_KERNEL_VERSION`. An unset
   variable selects an empty override and silently falls back to the released kernel.
3. Publish the Release development kernel for the daemon's RID, build Workbench
   `wwwroot`, and build/inspect `cratis/chronicle:<stamp>-development-slim` as in
   [docker-images.md](docker-images.md). Preserve generated proxy edits.
4. Run `use-nuget` with the client IDs Studio needs. Include transitive IDs missing
   from Studio CPM explicitly. Source the printed env and use its generated NuGet
   config when source mapping requires it. Verify local assets after restore.
5. Select the image and run Studio's actual solution/spec project:

   ```bash
   export CHRONICLE_KERNEL_VERSION="$stamp"
   cd "$consumer"
   dotnet build path/to/Studio.slnx -c Release -warnaserror
   ./<integration-project-dir>/bin/Release/<TFM>/<AssemblyName> <runner-specific-filter>
   ```

   Resolve the actual output and filter for `Source/Integrations/Specs/Specs.csproj`
   from the project's test runner and repository workflow.
   Without apphost use `dotnet <TargetPath.dll>`; only VSTest uses
   `dotnet test <project> -c Release --no-build --filter '<regression>'`.
   Inspect the current consumer workflow before claiming CI equivalence.
   Studio defaults kernel selection to the client version when the environment
   override is absent. Ensure logs show the stamped local image. For a local Debug check only, use `-p:StudioFullBuild=true` when
   analyzer coverage is required. Then run all required consumer gates, not only the filtered spec.
   Compare the running container's image ID with the locally built image.
6. If the bug remains, change Chronicle and repeat with a distinct stamp. If it
   passes, run `check` before commits/pushes, restore, unset overrides, check again,
   stop task-owned containers and review/apply stamp-scoped cleanup. Release the
   producer normally and bump Studio to released pins later; never commit local
   package versions or the local image selector.

When the spec fails because the local kernel refuses to start (for example a startup
requirement the consumer's container setup does not satisfy yet), that is a
real finding about the consumer, not about the overlay: read the container log
before changing the producer.

## Fundamentals → Arc (NuGet)

```bash
bash "$local" closure "Arc=$arc" "Fundamentals=$fundamentals"
```

Follow the printed commands.

Gates (Arc `dotnet-build.yml`), run in this order after sourcing the printed env:
`yarn install --immutable`; in `Source/DotNET/Screenplay.Embedded`: `npm ci --workspaces=false`,
`npm run typecheck`, `npm test`, `npm run build`; `dotnet build --configuration Release
-p:CratisSpecsTargetFramework=net11.0`; then, for each shard `python3 scripts/ci-test-shards.py projects --shard specs-N`
lists, `python3 scripts/ci-test-shards.py run --shard specs-N --configuration Release
--framework net11.0 --results <fresh-dir>` (it selects each project's own framework
and writes the TRX files that `verify-trx` expects). State which CI framework leg
this covered; the other leg is unverified until run. Inspect the current consumer workflow before claiming equivalence. Finish by listing Arc's `obj/project.assets.json` files for the stamp.

- Pass: the Fundamentals IDs in `project.assets.json` are at the stamp, the required build succeeds, every
  project the shard lists has execution evidence, and
  `python3 scripts/ci-test-shards.py verify-trx --shard specs-N --results <fresh-dir>` passes on the directory
  `run` wrote, because a runner can exit zero having run no tests.
- Pitfall: skipping the embedded viewer build can make `Screenplay.Embedded.Specs` fail
  with a 404 for the viewer. It is the missing step, not the overlay.
- Pitfall: Arc's own `@cratis/fundamentals` npm line is out of scope for the NuGet stamp.
- Skip producer specs when the producer is unchanged `origin/main`; its CI covered that SHA.

For a JavaScript Fundamentals fix, run the producer's build and `pack-npm`, then `use-npm` in
Arc and install. Include every affected workspace tarball so no transitive copy stays released.

## Components → Studio frontend (npm)

```bash
(cd "$components" && yarn install --immutable && yarn workspace @cratis/components run ci && yarn build)
stamp=$(bash "$local" stamp "$components")
(cd "$components" && bash "$local" pack-npm . "$stamp")
bash "$local" use-npm "$studio" "$stamp"
(cd "$studio" && yarn install)        # not --immutable: the overlay edits the lock
yarn why @cratis/components
```

Gates: from `Source/<App>` run `yarn ci` for each Studio application that uses
`@cratis/components` (Core, Admin, Editor, EventModels, Viewer, ScreenMigration), `node
scripts/generate-scene-package-catalog.mjs --check`, then in Core `yarn build` and the
`initial-bundle-guard.mjs` budget check, and `yarn build-storybook` where the script exists.

- Pass: every installed `@cratis/components*` copy is at the stamp (`yarn why` and the installed `package.json` files),
  `yarn why` shows one resolution, and every gate above exits 0.
- Pitfall: `yarn workspace @cratis/components run ci` builds only the core package. Run
  `yarn build` at the Components root before `pack-npm`, or the adapter tarballs have no
  `dist` and Studio fails with `Failed to resolve entry for package
  "@cratis/components.primereact"`.
- Pitfall: the root `package.json` version is a placeholder, so the stamp base comes from tags.
  Resolutions bypass the prerelease ranges that npm would otherwise ignore.

## Chronicle clients → Direct (NuGet)

Use `bash "$local" closure "Direct=$direct" "Chronicle=$chronicle"` and follow
its printed plan. The mapped `pack-nuget` command passes Chronicle’s packaging
properties as `--property` arguments and records the resulting stamp.

Run the affected backend targets from Direct's `build.yml` using the printed
NuGet overlay environment. Direct's workflow also has a separate affected-tests
job: build and run the module test projects the change can reach (include Core
and Assurance when selected) with that job's `SpecsOnly` configuration and runner,
and verify a nonzero test count. Do not launch a server for this, and do not require
Assurance for unrelated changes. The host target is `Source/Core/Core.csproj`, built
in Release and Debug with `-p:DisableProxyGenerator=true -p:CratisProxiesSkip=true`;
Debug adds `-warnaserror -m:1 -p:UseSharedCompilation=false`. For the Debug
architecture lane, build `Source/Architecture.Specs/Architecture.Specs.csproj`
with the same Debug flags, then run
`node .github/scripts/spec5-gate.mjs new --project Architecture.Specs`.
When the integration lane applies, build `Source/Specs.EndToEnd/Specs.EndToEnd.csproj`
in Debug as well and run `node .github/scripts/spec5-gate.mjs integration --mode new --shard "$shard"`
for each shard named by the workflow. Set up the lane's prerequisites first,
including the stamped kernel when the regression crosses that boundary.

- Partial result: a Release build proven against Direct's existing dependency floors is not the Debug and
  spec gates. Owner-controlled pin or analyzer changes can block those; check whether they block now
  and report them separately, not as one pass.
- Pass only when `verify-assets` confirms the planned Chronicle resolution and
  the applicable gates execute successfully. Report a lane you cannot run as
  unverified; a passing Release build does not stand in for Debug or specs.
- Pitfall: do not export `IsPackaging=true`. That variable leaks to nested
  `dotnet run` in Chronicle and can select multiple target frameworks.
- Pitfall: a consumer whose pins lag the producer's own pins fails with NU1109 or NU1605.
  That is the upgrade the consumer would need anyway; record the bump list.
- Pitfall: a released umbrella package can pull in a released package that is also stamped
  (here an AspNetCore package). Pin it with a direct reference or treat it as a finding.

## Screenplay → Stage and Studio (NuGet and npm)

```bash
bash "$local" closure "Stage=$stage" "Screenplay=$screenplay"
bash "$local" closure "Studio=$studio" "Screenplay=$screenplay"
```

Before executing either plan's pack commands, run `yarn install` and
`yarn workspaces foreach -Rt --from @cratis/screenplay-mcp-app run build`
from the Screenplay root; the .NET packages embed the built board. Build the
language workspace (`yarn build` at the root) before `pack-npm`. Use one stamp
for both plans; pack NuGet once and npm once. Run each plan's `verify-pack`
after packing, then run its overlay, restore and `verify-assets` steps. Studio
needs both the NuGet and npm resolution checks; install at its workspace root.

A focused reproducer is not CI equivalence. For Stage, build in Debug, use
`.github/spec-shards.py` as in `dotnet-build.yml`, and run the routed frontend
install, test and build (`npm ci`, `npm test`, `npm run build` under `Source/Frontend`)
whenever CI would, not only when the regression crosses the frontend.
For Studio, use the Debug backend lanes in `backend-specs.yml` with its warnings-as-errors
policy, then in each workspace that consumes the language package run `yarn ci`
(which includes tests and lint) and any further build that workspace's CI lane requires.
Run the reproducer in each affected consumer; report any live-service or skipped
lane as unverified. Finish with each plan's restore and leak checks.
- Pitfall: a repository without a committed lockfile fails `yarn install --immutable`; use plain
  `yarn install` there.
- Pitfall: yarn hoists to the root `node_modules`; check and install at the root.
- Pitfall: the packed language tarball must contain its built bundles. `pack-npm` uses `npm pack`;
  a package whose `files` lists a gitignored folder can ship only part of it. Compare the
  tarball file list with the package's `dist` folder.
- Pitfall: multi-hop. Studio keeps its released Stage; a binary break is a finding.

## Arc → Chronicle (NuGet)

By default, follow `bash "$local" closure "Chronicle=$chronicle" "Arc=$arc"`,
which plans both NuGet and the Workbench npm edge. Build the Arc embedded viewer
before packing Arc in either lane.

Choose this manual NuGet-only lane when the change does not require stamped npm
packages.

```bash
stamp=$(bash "$local" stamp "$arc")
bash "$local" pack-nuget "$arc" "$stamp" --property CratisSpecsTargetFramework=net11.0 Arc.slnx
bash "$local" verify-pack "$stamp" Arc --ecosystem nuget
bash "$local" use-nuget "$chronicle" "$stamp"
```

In a dedicated Chronicle shell, source the absolute `env` path printed by
`use-nuget`, restore the actual build and spec targets with any printed
`--configfile`, and run:

```bash
bash "$local" verify-assets "$chronicle" "$stamp" --consumer Chronicle --producer Arc
```

Run the gates in that same shell. Gates: Chronicle `dotnet build` in Release with `DisableProxyGenerator=true` and
`DisableDockerBuild=true`, the non-integration specs; Workbench `yarn install` then `yarn ci`
with `NODE_OPTIONS=--max-old-space-size=4096`.

- Pass: `verify-assets` exits `0`, and the build and every required spec assembly pass. Check
  the restored assets for each affected target, not just one build.
- If a spec fails with a `MissingMethodException`, check whether Chronicle's released Fundamentals
  pin is older than the one Arc was built against. Record the mismatch rather than changing the
  consumer's pins; use the three-repository proof if the fix spans both producers.
- Choose npm as well when the Workbench must exercise changed Arc packages.
  Run `pack-npm` in Arc, then `use-npm "$chronicle" "$stamp" --dir Source/Workbench`
  via the helper. Install in `Source/Workbench` and run `verify-assets --npm`
  with the same `--dir` before the Workbench gate. Use the normal `restore`
  command. If it detects unrelated lockfile edits, review its retained backups
  instead of discarding the file.

## Fundamentals → Arc → Chronicle under one stamp

```bash
bash "$local" closure "Chronicle=$chronicle" "Fundamentals=$fundamentals" "Arc=$arc"
```

Follow the printed commands under one stamp: they pack Fundamentals NuGet first,
then Arc NuGet in a shell that sources Arc's overlay env, then Arc npm for the
Workbench edge. One `verify-pack` checks the whole plan.

Before Arc's NuGet pack, source the `env` path printed by `use-nuget` in a dedicated
Arc shell and restore the pack and spec targets with any printed `--configfile`.
Verify the upstream selection:

```bash
bash "$local" verify-assets "$arc" "$STAMP" --consumer Arc --producer Fundamentals
```

Require the Arc gates above to pass, including building the embedded viewer,
before packing Arc NuGet. Build Arc's npm workspaces before its npm pack.

Run the Chronicle gates above: use Chronicle's printed `env` in a fresh shell
for the NuGet restore, build and specs, and install in `Source/Workbench` after
the printed `use-npm` command. Run both printed `verify-assets` checks.

Pass: all intended package resolutions are stamped, and the Chronicle build and required
specs pass in that same shell. A package or spec failure is a finding, not a pass. Restore
the overlay before repeating with a distinct stamp.

## Specifications candidate → Fundamentals generator specs

Before publishing a Specifications release candidate, pack it with the helper and
overlay it into Fundamentals, then build and run Fundamentals' generator and spec
projects. A generator regression then surfaces in minutes locally instead of after
the publish. Source the printed environment in the Fundamentals shell before restoring;
verify the stamped assets before running the gates. Report only what this run observed.

## AI corpus → CLI installation

Use the released CLI against the unreleased corpus checkout, not against a downloaded
corpus. Set `corpus` to the absolute checkout path and `scratch` to an absolute,
ignored scratch directory. Use a fresh, disposable Git workspace there for the install smoke. Select the profile,
harness, and languages affected by the change. For example, in that workspace:

```bash
cratis ai install --source "$corpus" --profiles cratis/engineering --harnesses pi --languages csharp,typescript
```

Require a successful install, then confirm the changed content reached the selected
harness and that files excluded by the selection were not installed. Do not use `--force`
to dismiss conflicts. Run the release's deterministic install-phase conformance check
from the corpus checkout:

```bash
(cd "$corpus" && cratis ai test --source "$corpus" --install-only --output json > "$scratch/install-report.json")
```

Require exit `0`, at least one `passed` result, and no result other than `passed` or
`skipped` with reason `no install-phase checks`. Inspect failures rather than treating an
empty or all-skipped report as success. `--install-only` does not launch a model session
or prove a harness loaded the instructions; record that boundary in the proof.
