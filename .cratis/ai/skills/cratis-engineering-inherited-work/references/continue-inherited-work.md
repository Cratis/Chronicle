<!-- cratis-ai-managed: skills/cratis-engineering-inherited-work/references/continue-inherited-work.md -->
# Continuing inherited work

## 5. Take over a continued item

Take responsibility for finishing the goal, not for defending the existing implementation.

1. **Continue where the user or policy says.** Default to a new branch that imports the original commits and adds your fixes as separate commits. Use in-place or stacked continuation only when asked, and never overwrite unrelated work or alter the original pull request without authorization.
2. **Bring the base in by merge.** Merge the freshly fetched base into the continuation branch and resolve each conflict by the work's intent and the base's newer invariants. When the combined result folds several sources or restores earlier commits, run **cratis-engineering-consolidation-guard** on it.
3. **Re-check claimed results.** Do not carry a "tests pass", "fixed" or "verified" claim forward. Reproduce the original failure, run the checks yourself through the repository's gates, and exercise the realistic workflow. Mocked green specs do not prove the user experience; state what stays unverified.
4. **Reconcile earlier review findings.** For every open or resolved review thread, decide: fixed in the current head, still open, or no longer applicable, with the commit or reason. Plan the next review pass with **cratis-engineering-review-rounds**; do not restart whole-change review for a delta.
5. **Recheck the source.** The original pull request may have gained commits while you worked. Fetch it again before reporting and merge or reconcile what arrived.
6. **Keep the issue truthful.** Claim, post meaningful events as new comments and close only as authorized following **cratis-engineering-issue-hygiene**; never edit existing issue text. Record the handoff state with **cratis-session-handoff** when the work will continue elsewhere.

## 6. Preserve contributor credit

- Keep original commits with their authorship and any co-author trailers; merge, never squash, so each contributor's commits stay in history.
- Credit the original contributors in the pull request description and link the original pull request.
- Use verified identities. Never guess an email address. Model attribution does not replace credit to a human contributor.
- If the delivery path forces a squash, say so before it happens and ask; do not choose it silently.
