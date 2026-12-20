<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/references/dependency-map.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Dependency map

## Contents

- Rows
- Using it
- Pack plan and verification scope
- Facts about the chains
- Extend it

`scripts/dependency-map.tsv` is a reference table of the producer-to-consumer edges between
Cratis repositories, the pack targets of each producer and the package IDs each ships.
`cratis-local-packages.sh` reads it (or the file in `CRATIS_LOCAL_MAP`, or `--map FILE`) to derive
one plan: which repositories to pack, in which order, and which IDs the feed must hold. It holds
no versions; read pins live from the consumer manifests (`Directory.Packages.props`,
`package.json`, `Dockerfile`).

## Rows

Tab-separated, `#` starts a comment.

| Row | Fields | Meaning |
| --- | --- | --- |
| `pack` | repo, eco, target, `PROP=VAL,...` | A pack target; the optional MSBuild properties are the `-p:` arguments the producer's own publish workflow passes. `closure` prints each as one `--property NAME=VALUE` argument of that row's `pack-nuget` command |
| `ids` | repo, eco, comma-separated IDs | The packages the producer ships in that ecosystem |
| `uses` | consumer, producer, eco, manifest | An edge; the manifest is the pin file, or the Yarn project directory for npm |
| `image` | repo, dockerfile, tag suffix | A producer image a consumer builds on |

`eco` is `nuget`, `npm` or `image`. For npm, `.` means the repository root.

## Using it

- Find every `uses` row whose producer is the repository you changed; those consumers
  pin its packages. A consumer may also reach the producer through another repository
  (Fundamentals reaches Chronicle through Arc as well as directly).
- Pack upstream first. Overlay the earlier producer into the next repository with
  `use-nuget`, pack that, then `restore` it. Use one stamp for the whole chain: `stamp`
  takes several producers, so generate it once and reuse the string.
- Read the closure: `closure [--train] CONSUMER=PATH PRODUCER=PATH...` (producers in dependency
  order) prints the commands to run, in order, from the plan; `plan CONSUMER PRODUCER...` prints
  the plan rows alone. Both exit 2 with a diagnostic on stderr and no stdout when the plan is
  invalid. Producers in a cycle cannot be packed together. To overlay Arc in Stage while using
  released Chronicle packages, run `bash "$local" closure "Stage=$stage" "Arc=$arc"` with the
  absolute worktree paths and follow the printed commands.
- Pack properties are `pack-nuget --property NAME=VALUE` arguments, one per `-p:` of that command
  only; never export them (an exported `IsPackaging=true` reaches Chronicle's nested `dotnet run`
  code generator and fails with a multi-target error).
- `--train` prints the train stamp (see [train-mode.md](train-mode.md)) instead of a local stamp.

## Pack plan and verification scope

The plan is a set of `(producer, ecosystem)` pack rows, overlay rows (a producer and the upstream
producers it consumes) and consume rows (the consumer's own edges), derived from the `uses` rows
for the names you list. It is rejected (exit 2) for an unknown or repeated name, no edge, a cycle
among listed producers, a wrong order, or a planned pack without `ids` or `pack` rows.

- If the plan packs packages, run `verify-pack STAMP --consumer C --producer P...` once, after
  the last pack. It checks that planned IDs exist at exactly STAMP and each planned NuGet
  dependency is exactly STAMP, [STAMP] or [STAMP, ) (an unreadable dependency element fails).
- For each package ecosystem selected in the consumer, run the printed `verify-assets` after
  restoring or installing dependencies. It checks that no planned ID resolves at another version
  and that at least one planned package from each producer on that consumer edge resolves.
  `--json` lists the resolved IDs only. Image-only plans use neither package check.
- Each command derives and checks the plan itself and keeps no state between runs.
- `verify-pack STAMP NAME...` and `verify-assets CONSUMER STAMP` without a plan are manual and
  weaker: they check the named repositories' IDs, or every stamped package the consumer resolves.

## Facts about the chains

- Arc and Chronicle depend on each other. Arc's Chronicle-facing packages are built against
  a released Chronicle, and Chronicle's clients against a released Arc. The same holds for
  Chronicle and Orleans. Record the nuspec dependencies and do not break the cycle.
- Image and package pins are coupled. A consumer that builds `FROM` a producer image may
  derive the tag from the producer's NuGet pin; check its publish workflow before tagging a
  local image.
- A repository you did not name keeps its released version: Stage reaches Arc, Chronicle
  reaches Orleans. A binary break through that hop is a finding about the consumer's pins.

## Extend it

Use an ignored scratch copy when the bundled map lacks an edge or package. Read pack targets
from the producer's release workflow, IDs from its packaged projects, and `uses` edges from
consumer manifests. Do not edit the installed map or the consumer's pins to make a proof pass.

For Arc → cli, the CLI pins and consumes Arc's Screenplay generation and embedded viewer
packages. For Chronicle client packs, include the v3 XUnit integration package in addition to
its separate XUnit integration package. To cover these entries, set `scratch` to an absolute
ignored directory and `local` to the helper's absolute path, then create this scratch map:

```bash
map="$scratch/release-dependency-map.tsv"
cp "$(dirname "$local")/dependency-map.tsv" "$map"
{
    printf 'uses\tcli\tArc\tnuget\tDirectory.Packages.props\n'
    printf 'ids\tArc\tnuget\t%s\n' 'Cratis.Arc.Screenplay,Cratis.Arc.Screenplay.Embedded,Cratis.Arc.Screenplay.Embedded.Generation'
    printf 'ids\tChronicle\tnuget\t%s\n' 'Cratis.Chronicle.XUnit.Integration.v3'
} >> "$map"
```

This also aligns Arc's pack property with its release build. For Arc → cli, pass
`--map "$map" "cli=$cli" "Arc=$arc"` to `closure` with the actual checkout paths. After CLI
restore, confirm all three Screenplay IDs resolve at the stamp in the CLI's assets as well as
running the printed `verify-assets` (which only requires some package from each producer).
For a Chronicle client proof, use the same `--map "$map"` so `verify-pack` checks the extra
XUnit ID. Keep the scratch map through verification; the printed commands pass it through.
