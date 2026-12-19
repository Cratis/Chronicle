---
applyTo: "**/*.cs,**/*.csproj,**/Directory.Build.props"
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/Directory.Build.props"
profile: framework
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/framework-dotnet.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Platform .NET targets

Read `global.json`, the build props and the project's target frameworks before choosing a language feature or runtime API, because the SDK selects syntax while each target decides which APIs exist.

- Preserve every supported target and build all of them. Guard a runtime API that an older target lacks with a target symbol (`#if NETn_0_OR_GREATER`) and an equivalent fallback.
- Never add `closed` to a published hierarchy, a public union to a multi-target contract, or a preview feature the project has not enabled, because each breaks or strands some consumer.
- Prefer extension blocks for new extension APIs, `field` for simple backing storage, `System.Threading.Lock` where every target has it, and collection-expression arguments such as `[with(capacity: n), .. items]` where the language version allows; do not rewrite existing code only to adopt them.
- Keep shared analyzer settings intact. Remove a null suppression only when every target agrees it is unnecessary; a per-target IDE0370 difference gets at most a project-local `suggestion` with a tracking issue.
- Run `dotnet format --verify-no-changes` before reporting style clean, because a green build does not enforce IDE0001 or IDE0002.

C# naming, structure and exception conventions: `cratis-engineering-csharp-conventions` (in `cratis/engineering/csharp`).
