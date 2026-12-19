---
applyTo: "**/*.cs,**/*.ts,**/*.tsx,**/*.go,**/*.kt,**/*.kts,**/*.java,**/*.ex,**/*.exs"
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
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-health.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code Health floor

Score Tier A and maintained Tier B code only (see the `criticality-tiers` rule); Tier C and generated files are not uplift targets.

- Keep changed files from declining; check the 9.5 floor separately because a passing safeguard does not prove it. Aim for 10 on new code.
- Batch at most one behavior-preserving uplift pass per file to avoid extra review cycles. Report a second scoring round as a finding; never build or test just for a score.
- Report before/after scores and the reason for any shortfall. Suggest follow-up rather than widening a narrow fix to reach 9.5.
- Prefer Cratis conventions to the metric. Report missing tools and unknown scores as unknown, not failed.

Follow `code-health-policy.txt` for tool order and reporting.
