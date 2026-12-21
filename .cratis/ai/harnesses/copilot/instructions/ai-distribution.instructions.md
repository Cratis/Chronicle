---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/ai-distribution.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Shared AI distribution

- Author shared corpus changes in `Cratis/AI`, generalized and free of private facts; never copy one consumer's `.cratis/ai` or native assistant folders into another repository, and keep consumer settings, private skills and repository knowledge local.
- Never hand-edit installed managed files, generated adapters or a marketplace wrapper, because the next update overwrites or flags them; install, update, roll back and remove through the channel that installed them (`cratis ai install`, `update`, `uninstall`), previewing with `--dry-run`.
- Use `cratis ai update --force` only after reviewing the modified managed files it will overwrite; `cratis ai status` exits nonzero when a managed file was modified, so CI can gate on it. In CI, install a pinned `Cratis.Cli` .NET tool with a .NET SDK that supports the package's target framework (currently .NET 11), with the .NET and ASP.NET Core runtimes it needs; a runtime-only image cannot run `dotnet tool install`. On macOS or Linux (x64 or arm64) you can instead use the matching pinned, self-contained native release binary, which needs no .NET runtime. Windows binaries (`win-x64`, `win-arm64`) ship only as release zips; the .NET tool remains the recommended Windows install.
- When stdin is redirected, pass `--profiles` and `--harnesses` to `cratis ai install` (`--languages` is optional), or it exits 5 before downloading the corpus. `cratis ai update` takes no selection options and reuses `.cratis/ai.json`; run `install` again to change the selection. Both take whatever the corpus source currently holds and the installed revision pins nothing; to reproduce a reviewed revision, point `--source` or `CRATIS_AI_SOURCE` at a fresh, full `Cratis/AI` checkout of that commit with no extra files, including ignored ones such as a `.env`, and supply it on every run. The CLI reads the selected corpus files from disk, not from Git's tracked tree, so extra files in selected directories are installed even when ignored and a clean `git status` is not enough; it asks Git only for `HEAD` to record the revision, and the source is not saved for later runs.
- Take third-party skills from `plugins` in `.cratis/ai.json`, never hand-copied, with `ref` pinned to a full commit hash. A plugin tag that moved stops `install` and `update` before any write; pass `--accept-moved-tags` only after reviewing the moved tag, because `--force` never accepts it.
- Never merge, overwrite or remove project context (repository documentation, `.cratis/ai/rules/project.md`, local bootstraps, user prompts) while installing, updating, rolling back or uninstalling, and never delete a project-owned prompt because an old corpus supplied one.
- Treat `mcp-servers.json` as launch capability, not permission: enable an optional server only once authorized, and opt out with `mcpServers.<id>.enabled: false` in `.cratis/ai.json`.
- Audit by reporting missing, stale, modified and dangling paths separately with the smallest repair, and change nothing unless asked; never remove user-owned or legacy adapters as a side effect of a canary.
- Do not treat an installed role prompt as delegation: confirm the subagent tool and role are available and return a distinct result before relying on them, because an installed file is not a running reviewer.
