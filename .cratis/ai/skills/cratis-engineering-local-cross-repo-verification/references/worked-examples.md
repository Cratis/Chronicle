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

Use absolute producer/consumer paths for your checkouts and the entry point's
`local` helper variable. These recipes define work to execute, not pre-verified
results. Substitute actual regression filters and CI commands; stop on a failed
step. Apply the helper runbook’s check/restore/cleanup sequence to both repositories.


## Chronicle kernel → Studio integration specs

1. Reproduce Studio's integration bug against its released client/kernel. Record
   the regression filter and inspect Studio's CI build/test commands.
2. Follow the helper’s closure plan for Chronicle → Studio. The mapped client
   filter includes the code-analysis package project. Require `verify-pack` to
   pass before using those client packages in Studio.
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
stamp=$(bash "$local" stamp "$fundamentals")
(cd "$fundamentals" && bash "$local" pack-nuget . "$stamp" Fundamentals.slnx)
bash "$local" use-nuget "$arc" "$stamp"
```

Gates (Arc `dotnet-build.yml`), run in this order after sourcing the printed env:
`yarn install --immutable`; in `Source/DotNET/Screenplay.Embedded`: `npm ci --workspaces=false`,
`npm run typecheck`, `npm test`, `npm run build`; `dotnet build --configuration Release
-p:CratisSpecsTargetFramework=net10.0`; then each project's evaluated Release/net10.0
spec executable (or `dotnet <TargetPath.dll>` without apphost) for each project that
`python3 scripts/ci-test-shards.py projects --shard specs-N` prints. Only identified
VSTest projects use `dotnet test <project> --no-build --configuration Release --framework
net10.0`. Inspect the current consumer workflow before claiming equivalence. Finish by listing Arc's `obj/project.assets.json` files for the stamp.

- Pass: the Fundamentals IDs in `project.assets.json` are at the stamp, the required build succeeds and every selected spec runner exits successfully.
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
NuGet overlay environment. The host target is `Source/Core/Core.csproj`, built
in Release and Debug with `-p:DisableProxyGenerator=true -p:CratisProxiesSkip=true`;
Debug adds `-warnaserror -m:1 -p:UseSharedCompilation=false`. For the Debug
architecture lane, build `Source/Architecture.Specs/Architecture.Specs.csproj`
with the same Debug flags, then run
`node .github/scripts/spec5-gate.mjs new --project Architecture.Specs`.
When the integration lane applies, build `Source/Specs.EndToEnd/Specs.EndToEnd.csproj`
in Debug as well and run `node .github/scripts/spec5-gate.mjs integration --mode new --shard "$shard"`
for each shard named by the workflow. Set up the lane's prerequisites first,
including the stamped kernel when the regression crosses that boundary.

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

The shipped map has the Screenplay pack target and npm ID, but no NuGet IDs.
Add the verified inventory to a scratch copy; do not edit the shipped map or
consumer pins. Set `scratch` to an absolute ignored directory and `local` to
the helper's absolute path:

```bash
map="$scratch/screenplay-map.tsv"
cp "$(dirname "$local")/dependency-map.tsv" "$map"
printf 'ids\tScreenplay\tnuget\t%s\n' 'Cratis.Screenplay,Cratis.Screenplay.CanonicalCorpus,Cratis.Screenplay.Conformance,Cratis.Screenplay.Contexts,Cratis.Screenplay.Contracts,Cratis.Screenplay.Matching,Cratis.Screenplay.Mcp,Cratis.Screenplay.Tool' >> "$map"
bash "$local" closure --map "$map" "Stage=$stage" "Screenplay=$screenplay"
bash "$local" closure --map "$map" "Studio=$studio" "Screenplay=$screenplay"
```

Before executing either plan's pack commands, run `yarn install` and
`yarn workspaces foreach -Rt --from @cratis/screenplay-mcp-app run build`
from the Screenplay root; the .NET packages embed the built board. Build the
language workspace (`yarn build` at the root) before `pack-npm`. Use one stamp
for both plans; pack NuGet once and npm once. Run each plan's `verify-pack`
after packing, then run its overlay, restore and `verify-assets` steps. Studio
needs both the NuGet and npm resolution checks; install at its workspace root.

For Stage, build in Debug and use `.github/spec-shards.py` as in `dotnet-build.yml`;
if the regression crosses the frontend, also run `npm ci --prefix Source/Frontend`,
`npm test --prefix Source/Frontend` and `npm run build --prefix Source/Frontend`.
For Studio, use the Debug backend lanes in `backend-specs.yml` and the frontend
builds for the workspaces that consume the language package. Run the reproducer
in each affected consumer; report any live-service lane you cannot run as
unverified. Finish with each plan's restore and leak checks.
- Pitfall: a repository without a committed lockfile fails `yarn install --immutable`; use plain
  `yarn install` there.
- Pitfall: yarn hoists to the root `node_modules`; check and install at the root.
- Pitfall: the packed language tarball must contain its built bundles. `pack-npm` uses `npm pack`;
  a package whose `files` lists a gitignored folder can ship only part of it. Compare the
  tarball file list with the package's `dist` folder.
- Pitfall: multi-hop. Studio keeps its released Stage; a binary break is a finding.

## Arc → Chronicle (NuGet)

```bash
stamp=$(bash "$local" stamp "$arc")
(cd "$arc" && bash "$local" pack-nuget . "$stamp" Arc.slnx)
bash "$local" use-nuget "$chronicle" "$stamp"
```

Gates: Chronicle `dotnet build` in Release with `DisableProxyGenerator=true` and
`DisableDockerBuild=true`, the non-integration specs; Workbench `yarn install` then `yarn ci`
with `NODE_OPTIONS=--max-old-space-size=4096`.

- Pass: Release build clean; every spec assembly passes; `project.assets.json` shows the stamp for
  every Arc ID.
- Finding when the consumer's other pins lag: the build passes, but the specs fail with
  `MissingMethodException` on a Fundamentals method the newer Arc calls, because Chronicle pins an
  older Fundamentals than Arc was built against. Record it; do not edit the consumer's pins.
- Pitfall: build the Arc embedded viewer before the .NET build, or the Arc build fails.
- Pitfall: Chronicle resolves Arc packages to the stamp only where its manifests pin them; a
  released package that depends on a released Arc package keeps that version. Record it.
- Choose npm as well when the Workbench must exercise changed Arc packages.
  Run `pack-npm` in Arc, then `use-npm "$chronicle" "$stamp" --dir Source/Workbench`
  via the helper. Install in `Source/Workbench` and run `verify-assets --npm`
  with the same `--dir` before the Workbench gate. Use the normal `restore`
  command. If it detects unrelated lockfile edits, review its retained backups
  instead of discarding the file.

## Fundamentals → Arc → Chronicle under one stamp

```bash
stamp=$(bash "$local" stamp "$arc")                 # one stamp, reused for every layer
(cd "$fundamentals" && bash "$local" pack-nuget . "$stamp" Fundamentals.slnx)
bash "$local" use-nuget "$arc" "$stamp"             # Arc builds against the new Fundamentals
(cd "$arc" && bash "$local" pack-nuget . "$stamp" Arc.slnx)
bash "$local" restore "$arc"
bash "$local" use-nuget "$chronicle" "$stamp"       # no IDs: every stamped Fundamentals and Arc ID
```

Gates: Chronicle Release build and the non-integration specs, as above.

Without package IDs `use-nuget` overrides every package in the feed carrying the stamp, so Chronicle
resolves Fundamentals at the stamp both directly and through Arc; naming only the Arc IDs would leave
its direct Fundamentals pin at the release and bring back the `MissingMethodException`.

- Pass: every spec assembly passes (no `MissingMethodException`), which the two-repository run does
  not achieve. A binary mismatch between layers disappears only when every layer carries the same stamp.
- Order: pack the upstream first, overlay it into the next repository, pack that, and so on;
  inspect the nuspec of each pack before overlaying it.
- A stamp is tied to the commit of the repository it was generated from. After changing any
  layer, generate a new stamp and repeat the chain.
