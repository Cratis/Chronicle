---
name: cratis-rtk
description: Use before choosing a command-output wrapper or when a wrapped command needs exact diagnostics. Not for choosing CI gates (use cratis-engineering-ci-gates).
license: LICENSE
compatibility: Local shell; rtk is optional and must already be installed.
---
<!-- cratis-ai-managed: skills/cratis-rtk/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Token-optimized commands

Exact output and real exit codes win over compression. A wrapper is not verification and never expands authority.

1. If `command -v rtk` finds nothing, use normal tools; do not install it or block work.
2. For human-readable output, let the configured PreToolUse hook rewrite Bash
   commands (for example `git status` → `rtk git status`). Without that hook,
   prefix each supported command, including each command in an `&&` chain.
3. For parsed output, exact paths/content/Git state, structured diagnostics or
   output that decides the next action, use the native command when no hook rewrites it; otherwise use
   `rtk proxy <cmd>`. Never sacrifice the producer's exit status.
4. If a wrapped inspection fails or hides the error, retry it with raw output.
   Before retrying an effectful command, verify whether its first attempt took
   effect and whether a retry is authorized.
5. Keep native commands in scripts, hooks and CI; do not add rtk to them.

Examples:

```sh
rtk git status
rtk proxy git diff --cached
rtk proxy git status --porcelain
```

For builds, lint and specs use the repository's authorized gate command. Do not
pipe a build or test into `grep`, `sort`, `head` or `tail` as gate evidence.
A filtered zero-error summary is not a successful check.

Check `rtk --help` for supported commands on the installed binary; use the
native command when there is no wrapper.

## Built-in tools and audits

A Bash-only hook does not wrap native file-reading or search tools. For broad exploration use
`rtk read`, `rtk grep` or `rtk find` in the terminal to reduce output. For small,
precise reads and exact replacement text, use the built-in file tools: rtk can
filter away the line needed for an edit. Raw output remains mandatory whenever
it drives an operation.

Use `rtk gain` to inspect savings and `rtk discover` to find missed compression in supported shell-tool history.
These are optimization aids, not quality-gate evidence. Setup is a human
responsibility.
