---
applyTo: "**/.cratis/ai/rules/issue-assignment.*"
paths:
  - "**/.cratis/ai/rules/issue-assignment.*"
profile: cratis/engineering
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/issue-assignment.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Claim the issue you start work on

- Claim once before editing issue-linked work: read the issue's state and assignees, and assign `@me` only when it is open and unassigned. Report a failed assignment and continue.
- Never guess an issue or repository, replace an assignee or reopen a closed issue, because each takes ownership away from someone without asking.
- Treat a request to work on an issue as authority for the claim only; comment, label or close only when the user's request includes that effect.
- Assign each pull request you open to the same user (`gh pr create --assignee @me`).
- Keep issues generic: never name a customer or a customer's customer.

Claiming, issue events, follow-ups and closure: `cratis-engineering-issue-hygiene`.
