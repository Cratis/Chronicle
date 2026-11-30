---
applyTo: "**/*.sh,**/*.ps1,**/scripts/**,**/.github/workflows/**,**/.cratis/ai/hooks/**"
paths:
  - "**/*.sh"
  - "**/*.ps1"
  - "**/scripts/**"
  - "**/.github/workflows/**"
  - "**/.cratis/ai/hooks/**"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/exit-codes-and-wrappers.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Exit codes and wrappers

- **[contract]** For our checkers, `0` means ran clean, `1` found defects and `2` could not run. For an external tool, interpret its documented codes; a wrapper must not turn failure, interruption or unknown into success.
- **[contract]** Preserve the child's status before filtering output. In Bash, use `pipefail` for aggregate pipeline status or capture `PIPESTATUS` immediately when an individual command's status matters. In PowerShell, capture `$LASTEXITCODE` immediately after a native command. Accumulate failures in loops; never rely on the last iteration.
- **[contract]** A clean checker reports examined counts. Its `--self-test` must plant known violations and detect every one; see `guards-and-fuses` for non-vacuity. Do not suppress errors to pass.
- **[convention]** Keep wrappers thin and name the failed subject in diagnostics.
