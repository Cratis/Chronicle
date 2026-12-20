---
applyTo: "**/*.cs"
paths:
  - "**/*.cs"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-quality.csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code quality — C#

Follow the shared [code-quality rules](./code-quality.instructions.md) alongside these C# rules.

- Keep public result shapes stable. Switch exhaustively over closed cases (one arm per case plus a default arm that fails loudly), and use strategies only when variants vary independently.
- Keep projections free of effects. Return work that must succeed before commit as a command operation; put durable effects in a reactor after commit.
