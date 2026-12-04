---
name: cratis-engineering-local-cross-repo-verification
description: Use when a downstream consumer must prove an unreleased upstream fix. Not for single-repository checks (use cratis-engineering-ci-gates).
license: LICENSE
compatibility: Bash and git on macOS or Linux; Windows through WSL. Requires the ecosystem tools used by the selected recipe.
---
<!-- cratis-ai-managed: skills/cratis-engineering-local-cross-repo-verification/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Local cross-repository verification

## Decide before waiting

Use real locally built packages to prove a producer fix at its consumer's package
boundary. A **producer** builds the changed library or image; a **consumer** is the
downstream repository that reproduces the bug. Start before opening the producer
PR whose purpose is that consumer bug, rather than publishing just to find out.
Also use this loop for:

- Consumer-blocking fixes, dependency features, and breaking-change trials.
- Release candidates in their main consumer.
- Cross-repository bisects and build/test timing comparisons against lower-layer main.
- Chained upgrades (Specifications → Fundamentals → Arc/Chronicle) without releasing each hop.

Prefer a release/preview for trivial changes, external consumers unable to use
the local feed, or CI-only behavior this loop cannot reproduce.

**Local verification replaces waiting, not shipping.** Other waits a candidate
can avoid are in `cratis-engineering-release-trains`.
After local proof, release
the producer through the normal authorized workflow and bump the consumer to the
released version. Local feeds, pins and images never go into production or a PR.
Single-repository work needs its own regression specs, not this overlay. Released
pin updates use ordinary dependency maintenance. For CI changes, follow the
`github-actions` rule where installed with an engineering profile. Use
`cratis-platform-prepare-release-pr` for the producer's PR body and label, and
`cratis-release-notes` for version announcements.

## Prepare

Execute [scripts/cratis-local-packages.sh](scripts/cratis-local-packages.sh), not
an improvised replacement. Run `bash "$local" --help` for syntax, prerequisites, and exit codes. Requires bash, git and node for package registry operations; add dotnet for NuGet, Yarn and npm for npm packages, Docker
for images, or the selected language toolchain. Check availability first:

```bash
local=/absolute/path/to/skill/scripts/cratis-local-packages.sh
producer=/absolute/path/to/producer
consumer=/absolute/path/to/consumer
bash --version
git --version
command -v dotnet # substitute node/yarn/docker for the selected recipe
```

Match the architecture of any locally built image to the test daemon.

Check disk space and preserve existing edits in both repositories. Use an isolated
worktree when a build regenerates tracked output. Inspect the consumer's own CI
commands before choosing the build, regression spec and full gate commands.

## Default: prove the consumer against local producer artifacts

1. Reproduce the regression with released dependencies. Name the consumer check and the inputs it needs before changing resolution.
2. Run `bash "$local" closure CONSUMER=PATH PRODUCER=PATH...` with producer names and absolute worktree paths in upstream order. Read [the dependency map](references/dependency-map.md) if planning fails or a repository is missing. Follow the printed stamp, pack, and `verify-pack` commands; require a passing verification after the last pack.
3. Apply the planned overlay and restore; run `verify-assets` to confirm the stamp. For an image-only boundary, choose the [image recipe](references/docker-images.md) instead and verify the running tag. For an unmapped package producer, choose the manual pack and verification steps in the runbook.
4. Run the original regression and the consumer’s required gates. If it still fails, diagnose before packing a new producer state; do not reuse a stale stamp.
5. Run `check` for leaks in both repositories before any commit or push. Restore overlays, unset local selectors, and run `check` again. Review cleanup targets before applying them. Ship upstream first and verify the downstream again with the released pins.

Read [the helper runbook](references/helper-runbook.md) for exact commands,
pass signals, environment configuration, cleanup, and safe recovery.

## Conditional recipes

- Read [references/dotnet-nuget.md](references/dotnet-nuget.md) when using NuGet, CPM, source mapping or IDE restore.
- Read [references/npm-yarn.md](references/npm-yarn.md) when packing frontend libraries or restoring Yarn overlays.
- Read [references/docker-images.md](references/docker-images.md) when publishing a kernel or selecting images in a consumer.
- Read [references/go-jvm-python-elixir.md](references/go-jvm-python-elixir.md) when the boundary uses another language toolchain.
- Read [references/worked-examples.md](references/worked-examples.md) when following Chronicle → Studio, Fundamentals → Arc, Components → Studio, Chronicle → Direct, Screenplay → Stage and Studio, Arc → Chronicle, or Fundamentals → Arc → Chronicle.
- Read [references/train-mode.md](references/train-mode.md) when verifying a downstream repository against a local release train (`stamp --train`).
- Read [references/other-environments.md](references/other-environments.md) when running on another developer machine or an agent host.

Read `scripts/npm-restore-check.cjs` when inspecting the read-only npm restoration
guard; `restore` executes it when npm files differ from the saved overlay state.
