<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/references/affected-tests.md -->
# Run only the tests a change can reach

## Contents

- When to use it
- Commands
- Levels
- What a change reaches
- What forces a full run
- Configuration
- Coverage maps
- How tests are selected
- Reports, replay and exit codes
- In a workflow

## When to use it

`cratis affected` is the Cratis CLI's change-based test selection for .NET repositories. Use it when the pull-request test lane is dominated by test projects the change cannot reach. It reads the project graph and, optionally, a committed coverage map per test project, and selects the test projects and tests a change can reach, with a report that says why each was chosen.

Use it to execute only compatible xUnit projects: the CLI invokes the built test executable with xUnit discovery, filter and result switches. A project recognized as a test project is not necessarily runnable by this CLI. Exclude incompatible projects from affected execution with `nonTestProjects` and keep them in a separate required lane using their own runner. Keep full runs on merge and on schedule.

With a known project graph, unusable maps or unverifiable filters normally widen selection. Failure to load the graph or configuration is different: it can leave no runnable plan. Before requiring this check, wire the guard or fallback in In a workflow.

## Commands

| Command | Does | Options |
| --- | --- | --- |
| `cratis affected select` | Decides what to run and writes the report; runs nothing | `--from <ref>` (default `origin/main`; the merge base with `--to` is used), `--to <ref>` (default `HEAD`), `--mode pr\|merge\|nightly` (default `pr`), `--level project\|test` (default `test`), `--run-all`, `--no-discovery`, `--framework <tfm>`, `--configuration <name>` (default `Release`), `--report-directory <path>` (default `affected-report`) |
| `cratis affected run` | Selects, then runs; in `merge` mode also refreshes the coverage maps | Everything `select` takes, plus `--results-directory <path>` (default `affected-results`, TRX files), `--collector dotnet-coverage\|coverlet`, `--parallelism <count>`, `--projects <paths>` |
| `cratis affected projects` | Lists the test projects, to split a merge-time run across jobs | `--to <ref>` |
| `cratis affected replay` | Replays merged changes against the maps committed before them, to measure the selection | `--branch <ref>` (default `HEAD`), `--count <n>` (default `100`), `--failures <file>`, `--report-directory <path>` |

Global CLI options accepted by all four commands:

| Option | What, when |
| --- | --- |
| `-o` / `--output <format>` | Use `auto` for context-sensitive output, `table` for terminal display, `plain` for tab-separated output, or `json` / `json-compact` for automation; read `selection.json` for the full plan |
| `-q` / `--quiet` | Request identifiers instead of details; combine with JSON output to get an identifier array, not the full plan |
| `-y` / `--yes` | Skips confirmation in commands that prompt; unnecessary for affected commands |
| `--debug` | Connection diagnostics for commands that use them; does not enable affected planner diagnostics |
| `--environment <name>` | Selects server environment for commands that read it; does not change local Git/project selection |

- `pr` mode selects what the change reaches. `merge` and `nightly` run everything when the project inventory is available.
- `--run-all` forces a full run, for example for a pull request labelled to run all tests.
- `--no-discovery` skips building affected test projects to discover new tests and verify the filters. Faster, but new tests are then caught only by the added-file policy.
- A test project that targets several frameworks needs `--framework`.

## Levels

| Level | Needs maps | Effect |
| --- | --- | --- |
| `project` | No | Reachable test projects run in full; the rest are skipped |
| `test` (default) | Yes | Inside an affected project only the tests that cover a changed file run. A project without a usable map runs in full |

Start with `--level project`. It needs no setup and already removes every unreachable test project. Move to `test` once maps are committed and a replay shows no missed failure.

## What a change reaches

A project is affected when a file in its directory changed, when it links a changed file from outside its directory, or when it depends, directly or transitively, on an affected project.

- Added project: it and its dependents are affected; a new test project runs in full.
- Removed project: resolved against the base graph, so what depended on it is affected.
- Renamed or moved project: a removal plus an addition.
- Source generator or analyzer: a change selects every test of every dependent test project, because coverage attributes generated code to generated files.

A project is detected as a test project when it references `Microsoft.NET.Test.Sdk` or an `xunit.v3` package, or sets `IsTestProject` to `true`. An explicit `false` wins over a test package. Detection classifies the graph; it does not select a runner.

## What forces a full run

`Directory.Build.props`, `Directory.Build.targets`, `Directory.Build.rsp`, `Directory.Packages.props`, `global.json`, `NuGet.config`, `.editorconfig`, `.globalconfig`, `.cratis/affected.json`, and any file outside every project directory.

## Configuration

`.cratis/affected.json` in the repository root. Every key is optional.

| Key | Meaning |
| --- | --- |
| `runEverythingTriggers` | Paths that force a full run. Setting it **replaces** the default list, so keep the defaults and add to them |
| `mappedPaths` | Paths outside every project that another job already handles, such as documentation; they do not force a full run |
| `testProjects` | Projects that are test projects by a convention the tool cannot see, such as one set in shared props |
| `nonTestProjects` | Fixtures or samples that reference a test package but are never run |
| `generatorProjects` | Projects that are source generators or analyzers although their project files do not say so |
| `addedFilePolicy` | What an added file selects: `project` (every unit covering any file of the same project; the safe default), `directory`, or `ignore` |
| `unmappedFilePolicy` | The same choice for a modified or deleted file no unit of the test project covered |
| `granularity` | The map unit: `class` (default) or `test` |
| `attributionGroup` | `unit` runs each unit alone when building maps; `namespace` runs the classes of one test namespace in one process and shares its coverage |
| `maxAttributionGroups` | Upper bound on attribution runs per project; neighboring namespaces then share a run, widening the selection, never narrowing it. `0` is unbounded |
| `buildArguments` | Arguments added to every build of a test project, for example switching analyzers off when another job runs them |
| `implicitReferences` | A project a test project uses without referencing it, such as a spec that starts a server from its build output. It is built first, and a change to it reaches that test project |
| `rollupThreshold`, `rollupMinUnits` | When at least this share of a namespace holding at least this many units is selected, the whole namespace is selected instead |
| `sampleRate` | A deterministic share of the unselected tests that runs anyway as a canary |
| `unionPreviousMap` | Union each new map with the previous one, to damp non-deterministic coverage |
| `maxFilterLength` | Longest filter passed to the runner in one batch; longer selections are split |

`directory` and `ignore` rely on the full merge and scheduled runs, because a file no test executed can still be read by reflection or type discovery.

## Coverage maps

A map records which source files each test unit executed.

- One file per test project at `.cratis/affected/maps/<project path>.json`, committed with the code.
- Written only by the full run on the default branch, never from a pull request.
- Deterministic text: an unchanged rebuild produces no diff.
- Attribution runs each unit in its own process under a coverage collector, `dotnet-coverage` by default. `--parallelism` runs several at once with `dotnet-coverage`; `coverlet` always runs one. `--projects` builds the maps of the named test projects only, so a workflow can run one job per project.
- A process per test class does not scale to thousands of classes; use `attributionGroup: namespace`, and `maxAttributionGroups` when there are hundreds of namespaces.

## How tests are selected

Per affected test project, changed files are measured from the commit the map was built at, so a stale map selects more.

1. Run all when a full-run trigger matched, the map is missing or has an unknown schema, or its build commit is not an ancestor of the tested commit (a force push or a shallow clone).
2. Select every unit that covers, or is declared in, a modified, deleted or renamed-from file.
3. Apply `addedFilePolicy` to files the map does not know and `unmappedFilePolicy` to files no unit covered.
4. Build the project, discover its tests and select every new one.
5. Roll up to a namespace when the thresholds are met; reaching the project root means run all.
6. Skip a project only when it is not affected, or nothing was selected and no test is new.

Before anything runs, the tool asks the test runner which tests the generated filter matches and compares that with the selection. A difference runs the whole project and says why.

## Reports, replay and exit codes

- `select` and `run` write `selection.json` and `selection.md` to the report directory and append the Markdown to the job summary.
- `replay` writes `replay.md` and `replay.json`: the median share of tests the selection would have run and, when `--failures` maps commits to the tests that failed in their real run, every failure the selection would have missed. Without that file it measures size only and cannot prove zero misses.
- `select` succeeds unless the repository or arguments are invalid. `run` returns the test result. `replay` exits `7` when a replayed change would have missed a failing test.

Replay a representative stretch of history with real failures before trusting `test` level on a required check.

## In a workflow

The shared `affected-tests` workflow selects on pull requests, runs the full configured lane with map refresh on default-branch pushes, and runs it in `nightly` mode on schedule or manual dispatch unless you override `mode`. See Test, maintenance and housekeeping workflows in `shared-workflows.md` for inputs.

**Do not require the shared check on its own.** If the CLI cannot load configuration, resolve the target commit or load its project graph, it can report `runEverything: true` with an empty `projects` list. The shared detector derives `run-tests` from that list, so the test job can skip and its final gate can pass. `--run-all` and the run-all label still depend on the same inventory.

Before making selection required, add a fail-closed guard or an independent full-test fallback using the repository's ordinary test commands. Run the guard where it can read the selection report even when the test job skips (for example, run your own selection step against the same checkout, base and flags). Reject unreadable or invalid plans and a full-run request without runnable projects, or require the independent full lane to succeed instead. Accept a no-test skip only when selection succeeded against the expected revision and a valid inventory proves no compatible project needs testing. Check test results for planned execution, including after a run-all decision. Exercise both a broken inventory and a legitimate no-test change before rollout.
