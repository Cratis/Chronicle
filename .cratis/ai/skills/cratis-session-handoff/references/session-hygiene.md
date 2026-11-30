<!-- cratis-ai-managed: skills/cratis-session-handoff/references/session-hygiene.md -->
# Session hygiene

## Session hygiene

- One repository and one task per session. A second task makes the handoff
  ambiguous about what is current.
- At a milestone, start a fresh session from a handoff instead of running one
  session all day; quality drops as context fills.
- Delegate log, diff and CI digests where the harness allows it; reading raw
  output spends context on bytes the decision does not need.
- A truncated view is never gate evidence. Read the full result or the exit
  code before claiming a check passed.
- Explore an alternative design in a branch of the session or a fresh one, so
  the original plan is preserved.

## Avoid losing information

Record jobs and subagents as soon as they start. List every checkout touched,
including secondary repositories. Carry unanswered questions with their owner
and status, and quote active user directives verbatim.
