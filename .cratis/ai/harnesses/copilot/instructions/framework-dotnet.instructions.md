---
applyTo: "**/*.csproj"
paths:
  - "**/*.csproj"
profile: framework
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/framework-dotnet.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Platform .NET conventions

Read `global.json`, build props and the project before choosing language features or runtime APIs. A language feature supported by the compiler is not permission to use a runtime API absent from another target. Preserve every supported target, guard target-specific code, and build all affected targets.

- Prefer extension blocks for new extension APIs where supported; do not rewrite existing ones incidentally. Prefer `field` for simple backing storage and `System.Threading.Lock` where all targets support it.
- Do not add `closed` to a published hierarchy, or introduce preview features that the project does not support.
- Respect existing analyzer enforcement. Remove null suppression only when unnecessary on all targets; if only some targets need a suppression flagged by IDE0370, use at most a project-local `suggestion` setting with a tracking issue and verify all targets. Do not weaken shared rules.
