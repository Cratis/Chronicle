<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/references/trim-and-aot-ratchets.md -->
# Arc trim and NativeAOT ratchets

Use these checks for changes that can affect Arc's trim/AOT diagnostics or behavior after publishing. Keep ordinary builds and specs: an analyzer baseline cannot prove the published application works, and a green acceptance run cannot prove there were no analyzer regressions.

## Diagnostic ratchet

Arc's Trim/AOT Ratchet runs for relevant, non-draft code PRs into `main`, nightly for drift, and on manual dispatch. Keep the PR classifier wide enough to cover libraries, samples, acceptance specs, SDK and build settings, diagnostic configuration and the check itself. Do not replace the PR verdict with a scheduled report.

The ratchet discovers the projects that import the shared analysis settings and builds them with `CratisAotAnalysis=true` using the repository SDK. It compares exact diagnostic counts by code, repository-relative file and target framework, not line or message. Added diagnostics or suppressions fail; removed ones also require a baseline update in the same PR so the improvement cannot be lost. It counts trim, AOT and single-file suppressions, including applicable warning pragmas, `NoWarn` and severity settings. Fix the unsafe path rather than hiding the warning. Review baseline diffs for regressions; a regenerated baseline alone is not approval.

| Ratchet operation | What, when |
| --- | --- |
| No arguments | Build and compare to the tracked baseline; the normal verification |
| `--update` | Rebuild and rewrite after confirming the change is a real improvement |
| `--sarif <dir>` | Keep the analyzer reports for investigation |
| `--no-build` | With `--sarif`, compare reports already produced; do not reuse stale evidence for a gate |
| `--self-test` | Check the ratchet comparison logic without building |

Exit `0` matches the baseline, `1` differs, `2` means the build or checker failed.

## Published acceptance ratchet

Publish the sample host per variant, then run HTTP command and query specs against the **published executable**, not the build output or an in-process substitute. Arc verifies a standalone host and a host backed by a Chronicle kernel. The release matrix exercises `Untrimmed` and `NativeAot`; `Trimmed` is a supported sample publish setting but is not in the current gate because the linker crashes. These are `CratisSamplePublish` values: `Untrimmed` is the reflection-disabled framework-dependent control, `Trimmed` links self-contained output, and `NativeAot` compiles native output. Keep intermediate paths separate between variants. A NativeAOT publish failure for the Chronicle-backed host is reported but currently non-blocking; only a successfully published variant proceeds to acceptance. Do not count that exception as a passing NativeAOT acceptance run. Publish warning and image size logs are useful diagnostics, not compatibility verdicts.

The outcome checker owns the verdict, not the runner exit alone. Require valid TRX, the tracked fact count, consistent counters, unique fact names and no skipped or unexecuted facts. `Untrimmed` allows no expected failures. Other variants may record named known failures with tracking issues, but the PR cannot add expected failures relative to the base manifest. Unexpected failures fail; unexpected passes also fail until the obsolete expectation is removed. Keep publish logs, app logs and TRX to distinguish a build/publish failure, a startup failure and a failed assertion.

| Outcome checker option | What, when |
| --- | --- |
| `--trx <file>` | Require the result file from the published-host acceptance runner |
| `--variant <name>` | Apply the expectations for the variant that was published |
| `--manifest <file>` | Use another host's tracked outcome manifest; omit for the standalone sample |
| `--base-manifest <file>` | Compare against the PR target's manifest so a new expected failure cannot hide a regression |
