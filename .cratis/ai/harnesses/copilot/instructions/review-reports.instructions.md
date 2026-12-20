---
applyTo: ".cratis/ai/skills/cratis-code-review/**,.cratis/ai/skills/cratis-security-review/**,.cratis/ai/skills/cratis-performance-review/**,.cratis/ai/agents/**,.cratis/ai/prompts/**"
paths:
  - ".cratis/ai/skills/cratis-code-review/**"
  - ".cratis/ai/skills/cratis-security-review/**"
  - ".cratis/ai/skills/cratis-performance-review/**"
  - ".cratis/ai/agents/**"
  - ".cratis/ai/prompts/**"
profile: framework
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/review-reports.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Shared review reports

Code, security and performance reviews share one report contract; keep it identical across the review skills, agents and prompts, refining findings with domain risk labels only. Tier C work (`criticality-tiers`) needs no review.

- Keep the sections **Blockers**, **Suggestions**, **Dismissed (with reason)**, **Verdict** in that order, writing `None` for an empty one, plus a **Not examined:** line naming every path, surface, check or axis not covered, because an unexamined surface is not verified.
- Make each blocker name evidence (file and line), its concrete consequence and a correction, never a rule number. Reserve **[BLOCKING]** for must-fix findings, and never manufacture a finding or dismissal: an empty Blockers section is a complete review.
- Use only **Approved**, **Approved with suggestions**, **Changes requested** (any blocker) and **Incomplete** (required evidence missing, no blocker). Failure, silence, cancellation or a gate that could not run is never approval.
- Combine reviews by keeping each report and giving one verdict: any blocker gives Changes requested, else any Incomplete gives Incomplete, else any suggestion gives Approved with suggestions.
- Treat a security reviewer's NOT PASS as blocking until fixed and re-reviewed or explicitly accepted by the risk owner.
- List only the commit ranges actually reviewed and name unreviewed deltas; dirty-tree feedback is never reusable approval.
- Review only the delta in a follow-up round, carrying findings forward by stable ID, and cap a work item at three rounds; retries and fallbacks do not reset the cap, and suggestions alone never justify another.
- Run the reviewer on a different provider family where the harness allows (`reviewIndependence: different-provider`), else state `single-provider`. A provider or tool error makes the review Incomplete with one fallback, never a verdict.
- Express these sections through a workflow's typed review envelope when one is required, without adding fields or a competing report.
- Flag an uncited behavior change on a trust-boundary or wire surface as a blocker (`published-contracts`).

Dispatching rounds and pausing the writer: `cratis-engineering-review-rounds` (profile `cratis/engineering/core`).
