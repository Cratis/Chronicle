<!-- cratis-ai-managed: skills/cratis-engineering-decision-record/references/decision-scope.md -->
# Decisions that do not belong in a record

## When you do not

- **Session notes, plans, handovers, status boards.** Those are work records.
  They belong in the repository's ignored local working directory, never in
  the decision folder.
- **Product or API documentation.** A record says what was chosen and why; the
  documentation says how the thing works. Use the documentation workflow.
- **A work item's status.** "Blocked on X" is a work item field, not a decision.
- **A reversible choice inside your own scope that nobody will re-litigate.**
  Make it and move on; see the significance test in step 3.
- **An implementation request or an issue's proposed plan.** A request to do the
  work authorizes ordinary in-scope implementation; it is not automatically a
  request to create or accept an architectural record. Apply the significance
  test and ask only about a concrete unresolved choice with meaningfully
  different consequences.
- **A decision this repository does not own.** Company-level and portfolio
  decisions live in the record set that owns them. Cite that id; do not copy the
  record into a repository that cannot supersede it.
