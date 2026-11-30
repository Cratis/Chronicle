---
applyTo: "**/*.cs,**/*.ts,**/*.tsx,**/*.go,**/*.kt,**/*.kts,**/*.java,**/*.ex,**/*.exs,**/*.csproj,**/package.json,**/go.mod"
paths:
  - "**/*.cs"
  - "**/*.ts"
  - "**/*.tsx"
  - "**/*.go"
  - "**/*.kt"
  - "**/*.kts"
  - "**/*.java"
  - "**/*.ex"
  - "**/*.exs"
  - "**/*.csproj"
  - "**/package.json"
  - "**/go.mod"
profile: framework
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/framework.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Platform sources

This repository is a Cratis library or tool, not an application built on one.

- Match the layout of the area being edited: packages by what they build, not by feature slice. Do not add application commands, read models or slice folders to library source.
- A public type, attribute, wire shape, persisted shape, generated output or CLI option is a contract for every consumer. Find its consumers before changing it; treat a removal, rename or changed result as breaking.
- Run the existing focused check that covers the change. Add or extend a spec only for uncovered public behavior.
- Generators and analyzers ship their output as public surface. Change the generator, not the generated file.

Use the `cratis-platform-contribute-change` skill (in `cratis/engineering/core`) to locate the contract and its focused check, and `cratis-platform-prepare-release-pr` (in `cratis/engineering/core`) for the release note and label.

For platform .NET implementation, SDK or analyzer changes consult `framework-dotnet.md`.
