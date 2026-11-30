<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/compare-evidence.md -->
# Match the evidence to the decision

| Signal | What to trace before naming the slice |
| --- | --- |
| One gesture sends several requests or updates several tables | Find the decisions and transaction boundaries. Neither request count nor table count tells you how many business facts occurred. |
| Generic update route | Compare its callers: correcting a spelling and transferring ownership may have different actors, rules and outcomes. |
| A successful submission | Look for the actual uniqueness or duplicate-request rule. One success proves neither. Distinguish authenticated identity from editable form data. |
| Mock or seeded row | Treat the test as a hypothesis. Find the production path that could produce this state before proposing any history as `given`. |

Match the evidence to the enforcement point. Preserve the observed refusal text in `then error` for a `validate` or `require` rule; for authorization use `authorize` and `then denied`. A unique index is a candidate for an append-time constraint: find **every** fact that sets or changes the value before writing the rule. After acceptance, compare only the bounded revision or traffic interval in question. Reopen a slice when the command, message, access rule, fact or returned field changed. Moving unchanged logic into a new file changes the evidence location, not necessarily the model.

## Example: compare Library registration and listing

Suppose the agreed examples require registration for Aster and refusal for a blank name. Use one table by slice and example. Mark each comparison **matched**, **changed** (different outcomes), **missing from model**, **missing from implementation** or **unverified**. In reconstruction, replace the baseline and status with candidate meaning; there is nothing to match against.

| Slice / example | Baseline | Finding |
|---|---|---|
| RegisterAuthor / librarian submits Aster | Record registration for author ID `11111111-1111-4111-8111-111111111111` | Matched by inspection: the handler returns `AuthorRegistered` with `Name = Aster` for that ID; the command pipeline appends it. |
| ListAuthors / read after registration | Show Aster under the same ID | Matched by inspection: the projection keys the row by event source and takes the name from the payload. Observed in the supplied screen result: Aster is visible, not the ID. |
| RegisterAuthor / blank name | Refuse; no registration | Unverified: the handler has no guard. Check the validator registered for this entry point or an existing request-level example; a handler-only test bypasses that decision. |
