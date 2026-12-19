---
applyTo: "**/*.sh,**/*.py,**/*.mjs,**/*.cjs,**/*.ps1,**/scripts/**,**/tools/**,**/.github/workflows/**,**/.cratis/ai/hooks/**"
paths:
  - "**/*.sh"
  - "**/*.py"
  - "**/*.mjs"
  - "**/*.cjs"
  - "**/*.ps1"
  - "**/scripts/**"
  - "**/tools/**"
  - "**/.github/workflows/**"
  - "**/.cratis/ai/hooks/**"
profile: framework
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/scripting.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Scripts and tooling

- These rules choose the language of scripts and tooling you add to a repository. When asked to fix an existing script, workflow step or snippet, fix it in its own language and do not rewrite it in another language unless asked, because the person asked for that script. The only exception is porting Python that is not part of a Python package, including inline Python in a shell step, described below. In Bash, check exit codes explicitly; use strict mode (`set -euo pipefail`) only where it keeps the script's intended behaviour, and do not change the caller's shell options in sourced or interactive snippets.
- Write repository scripts, CI helpers and tooling in Node with only `node:` built-ins (`.mjs`, or `.ts` limited to erasable syntax: no enums or parameter properties), because Node and the .NET SDK are the only runtimes every Cratis build machine and runner has.
- Use a C# file-based app (`dotnet run --file tool.cs`, pinned `#:package`) only when the script needs .NET, Cratis libraries or product types, and never in hooks or per-call hot paths, because of its startup cost.
- Write hooks under `.cratis/ai/hooks` in Bash 3.2-compatible shell or Node, because macOS ships Bash 3.2. Read a hook's small stdin payload with `IFS= read -r -d '' x || true`, not `$(</dev/stdin)`.
- Add no Python scripts or `python`/`python3` workflow steps except in a Python package and its build tooling, such as a Python client package and the steps that generate, test and publish it, even when the rest of the repository is not Python. Keep a Python package's existing Python scripts in Python and its existing shell steps in shell unless asked to rewrite them. Port any other existing Python script to Node in the change that substantially edits it. This includes inline Python in a shell step: port only the inline Python and leave the surrounding shell as it is.
- As an agent, edit files with the edit or write tools, query JSON with `gh --jq` or `jq`, and run ad-hoc logic with `node -e` or `node --input-type=module`. Never use `python3 -c` or rewrite files by script, because a scripted rewrite escapes per-edit review.
