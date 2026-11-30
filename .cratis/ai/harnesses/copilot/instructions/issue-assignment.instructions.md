---
applyTo: "**/.cratis/ai/rules/issue-assignment.*"
paths:
  - "**/.cratis/ai/rules/issue-assignment.*"
profile: cratis/engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/issue-assignment.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Claim the issue you start work on

Before editing issue-linked work, read **cratis-engineering-issue-hygiene**.
Claim once at start: read state and assignees, assign `@me` only if open and
unassigned. Never guess an issue/repository, replace an assignee or reopen a
closed issue. Report assignment failures and continue. The request to work on
the issue authorizes this claim only, not comments, labels or closure; those
need the user's request.

Assign each PR you open to the same user: `gh pr create --assignee @me`.

Issues stay generic: never name a customer or a customer's customer.
