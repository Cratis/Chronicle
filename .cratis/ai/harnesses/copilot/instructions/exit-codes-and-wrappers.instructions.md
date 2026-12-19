---
applyTo: "**/*.sh,**/*.ps1,**/scripts/**,**/.github/workflows/**,**/.cratis/ai/hooks/**"
paths:
  - "**/*.sh"
  - "**/*.ps1"
  - "**/scripts/**"
  - "**/.github/workflows/**"
  - "**/.cratis/ai/hooks/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/exit-codes-and-wrappers.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Exit codes and wrappers

An exit code is the verdict; a wrapper that loses it turns a red run green.

- Exit our checkers `0` for ran clean, `1` for found defects and `2` for could not run, and report `2` as "not run", never as clean or as defects. Interpret an external tool by its documented codes; never map failure, interruption or unknown to success.
- Preserve the child's status before filtering output: `pipefail`, or `PIPESTATUS` captured immediately, in Bash; `$LASTEXITCODE` immediately after a native command in PowerShell. Accumulate failures across a loop instead of trusting its last iteration. Under `-e` (GitHub Actions' `shell: bash` enables `errexit` and `pipefail`, and `set -uo pipefail` does not turn it off), capture an external command's code with `status=0; tool || status=$?` before branching on it, because a failing `tool; status=$?` exits before the capture. Bash ignores `-e` inside a function or compound command on the left of `||`, so such a wrapper must propagate each failure explicitly or a failed step falls through to a later success and reads as `0`: `step || return $?` inside a function, `( step || exit $?; … ) || status=$?` for a subshell group.
- Ship a `--self-test` that plants known violations and fails unless it detects every one, because a checker that cannot fail proves nothing (non-vacuity: `guards-and-fuses`).
- Never add `|| true`, discard stderr or swallow an error to quiet a gate, because that silently stops checking.
- Keep wrappers thin and name the failing subject (path, id, rule) in the failure line, so the failure is actionable without a rerun.
