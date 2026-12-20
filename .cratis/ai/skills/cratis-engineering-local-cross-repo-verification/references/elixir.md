<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/references/elixir.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Elixir and Mix

## Contents

- How the substitution works
- Package map
- Default path
- Kernel image boundary
- Capability catalog
- Not supported in this SDK

## How the substitution works

The helper has no Mix commands, and Mix cannot install a local Hex tarball. Instead, a
disposable copy of the consumer replaces the Hex dependency with a `path:` dependency on the
producer's package directory. The proof is the consumer against the producer's source, not the
archive a release publishes; the producer commit takes the place of the stamp, so record it with
the result. `mix deps.get` rewrites `mix.lock`, which is why the edit never happens in the
consumer checkout.

Paths such as `/abs/Chronicle.Elixir` are placeholders; `$local` is the helper path from the
skill's Prepare step.

## Package map

| Repository | Package directory → Mix app | Cratis dependencies |
|---|---|---|
| Chronicle (kernel) | `Source/Clients/Elixir` → `cratis_chronicle_contracts` | none |
| Chronicle.Elixir | `Source/chronicle` → `cratis_chronicle` | `cratis_chronicle_contracts` from Hex |
| Arc.Elixir | `Source/arc` → `cratis_arc` | `cratis_chronicle` from Hex |
| Arc.Elixir | `Source/arc_mongodb` → `cratis_arc_mongodb` | `cratis_arc` by path inside the repository |

Each package is its own Mix project: run every command in the package directory, as CI does.
The contracts package generates its code at build time: in the Chronicle worktree run
`Source/Kernel/Protobuf/generate-protos.sh`, then `Source/Clients/Elixir/generate-protos.sh`,
before a consumer uses it by path.

## Default path

The example proves an unreleased Chronicle.Elixir fix in Arc.Elixir.

1. **Reproduce.** In `Source/arc`, run `mix test path/to/regression_test.exs` with released
   dependencies. Done when it fails for the reported reason.
2. **Producer.** In `Source/chronicle`, run the producer's CI steps (`mix deps.get`,
   `mix format --check-formatted`, `mix compile --warnings-as-errors`, `mix test`) and commit the
   change. Done when `git -C /abs/Chronicle.Elixir status --porcelain` prints nothing; record
   `git -C /abs/Chronicle.Elixir rev-parse HEAD`.
3. **Copy.** Commit the regression test, then
   `git -C /abs/Arc.Elixir worktree add --detach /abs/scratch/arc-copy`.
4. **Substitute.** In the copy's `Source/arc/mix.exs`, replace the Hex dependency with
   `{:cratis_chronicle, path: "/abs/Chronicle.Elixir/Source/chronicle", override: true}`, then
   run `mix deps.get`. `override: true` keeps Mix from rejecting the path when another
   dependency also requires the package.
5. **Verify resolution.** `mix deps` lists `cratis_chronicle` with the producer path. Done when
   it does; a Hex version there means the edit did not apply.
6. **Prove.** In the copy, run the regression test and every CI step of each affected package
   (`Source/arc`, then `Source/arc_mongodb`, which uses `Source/arc` by path). Done when all pass.
7. **Clean up.** Inspect `git status --short` and the diffs in the disposable copy. After
   confirming only the substitution and its lock update, run `git restore -- Source/arc/mix.exs
   Source/arc/mix.lock` there. Inspect any other changed lockfile before restoring it; preserve
   unrelated work. When the copy is clean, remove it with `git worktree remove`
   without force. Run `bash "$local" check` on both original repositories and
   `git -C /abs/Arc.Elixir diff --exit-code -- '*mix.exs' '*mix.lock'`. Done when both are clean.
8. **Ship.** Release the producer, then update the consumer's Hex requirement and lockfile
   through its normal workflow and rerun its CI steps.

## Kernel image boundary

Build the image as the Docker images reference describes, using the `-development` variant
(MongoDB included). Chronicle.Elixir excludes its `integration` tests unless
`CHRONICLE_INTEGRATION_CONNECTION_STRING` is set, so a green run without it is not proof. From
Chronicle.Elixir's `Source/chronicle`:

```bash
stamp=$(bash "$local" stamp /abs/Chronicle)
docker run -d --rm --name chronicle-elixir -p 127.0.0.1:35000:35000 "cratis/chronicle:$stamp-development"
until curl -skf https://localhost:35000/health > /dev/null; do sleep 2; done
CHRONICLE_INTEGRATION_CONNECTION_STRING=chronicle://chronicle-dev-client:chronicle-dev-secret@localhost:35000 \
  mix test --include integration
docker stop chronicle-elixir
```

Review `bash "$local" clean --stamp "$stamp"`, then repeat it with `--apply` to remove the tag.

## Capability catalog

- `{:app, path: DIR, override: true}` in a disposable copy: the substitution.
- `mix deps.get`, then `mix deps`: fetch and confirm where each dependency resolves.
- `mix format --check-formatted`, `mix compile --warnings-as-errors`, `mix test`: the Cratis CI
  steps, per package directory.
- `CHRONICLE_INTEGRATION_CONNECTION_STRING`: includes Chronicle.Elixir's kernel integration tests.
- Helper `stamp`: names a local kernel image. `check`: finds stamps in changed and untracked
  files; blind to `path:` dependencies. `clean --stamp`: removes that stamp's image tags.

## Not supported in this SDK

- `closure`, `plan`, `--map`: the dependency map has no Mix rows; use the package map.
- `pack-*`, `verify-pack` and proving the Hex archive: a path dependency reads source. A clean,
  committed producer removes the main difference; a defect in what the archive contains can only
  be proven after the release.
- `use-*`, `--composition`, `--pin-transitive`, `--private-cache`, train overlays: substitute
  each producer by path, checked out at the state you want.
- `verify-assets`: use `mix deps`.
- `restore`, `list`, `finish`, `--task`, `clean --expired`: path substitutions leave no records;
  remove the disposable copy.
