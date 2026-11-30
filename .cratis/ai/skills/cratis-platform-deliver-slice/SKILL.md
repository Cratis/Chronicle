---
name: cratis-platform-deliver-slice
description: Use when implementing an accepted full-stack slice across command, read model and screen, or coordinating delivery across several accepted slices. Not for invoking Stage generation (use cratis-stage-render-slice).
---
<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/SKILL.md -->

# Register an author and show the new row

Implement one slice at a time. If the request covers several accepted slices, [coordinate delivery](references/coordinate-slices.md) before starting implementation.

For manual implementation, take the owner of the history and the accepted examples from the event model (`cratis-modeling-design-event-model` in `cratis/screenplay`) or from the Screenplay handoff (`cratis-screenplay-handoff-slice` skill in `cratis/screenplay`). An accepted Screenplay model does not require Stage generation. For generation, see `cratis-stage-render-slice` (in `cratis/stage`).

If there is no development host yet, use the `cratis-platform-start-application` skill (installed by the `cratis/application/csharp`, `cratis/application/kotlin` or `cratis/application/java` profile for the chosen backend) to choose and run the bootstrap recipe.

For Library, registration is a state change; the Authors list is its consuming state view. Agree that a librarian can register Aster once and see exactly one new row without refreshing. If the owner hasn't decided what happens on an empty name, resolve that before coding a validator.

1. Confirm the [host](../cratis-arc-host-application/SKILL.md) reaches the intended Chronicle store (`cratis-chronicle-connect-application`) and [read-model storage](../cratis-arc-connect-storage/SKILL.md). Work in a disposable namespace. Check which artifacts the target already generates; do not edit generated output or implement a second owner for the same behavior.
2. In the registration feature, [declare RegisterAuthor](../cratis-arc-declare-command/SKILL.md) and [validate its input](../cratis-arc-validate-command/SKILL.md). Declare the accepted fact (`cratis-chronicle-record-event`) with the name in its payload. The command's author ID addresses one author's history; never use it as the event type ID. Keep the registered type ID stable (for example, the C# type name `AuthorRegistered`) when evolving the stored event (`cratis-chronicle-evolve-event`). Follow the pipeline for the application's SDK so one acceptance appends exactly once. Prove the append and refusal before deriving a client. If the backend isn't ready, report a partial slice rather than stubbing a successful registration in the browser.
3. Project the authors list (`cratis-chronicle-project-view`): the row ID comes from the event source, the name from `AuthorRegistered`. Expose it via the observable [AllAuthors query](../cratis-arc-expose-query/SKILL.md). Prove that a fresh query as the librarian returns the registered ID before deriving the client.
4. [Generate the client](../cratis-arc-generate-proxies/SKILL.md) from the backend. Submit the command (`cratis-components-submit-form` skill in `cratis/components`) once from the dialog and display the rows (`cratis-components-display-list` skill in `cratis/components`) from `AllAuthors`. The query supplies the new row; don't also insert one into local state.
5. For a one-off check, open Authors as the librarian and register a fresh name. Wait for the row without reloading, then check that a fresh query returns exactly one matching row with the same identity. Verify the agreed empty-name refusal in a [backend scenario](../cratis-specifications-exercise-backend/SKILL.md): the reason identifies the name rule and no event was appended. A disabled button alone does not prove backend refusal.
6. [Reconcile the whole slice](references/contract-reconciliation.md) in both directions and name the executable witness for each contracted scenario before reporting delivery.

If a fresh query returns the correct row but the open list stays stale, [diagnose the live query](../cratis-arc-diagnose-live-query/SKILL.md). If the failing boundary is unknown, trace the missing update (`cratis-platform-diagnose-slice` skill in `cratis/application/arc-chronicle`) before changing the form or projection. Report the observed result against the accepted example, not a list of generated files.
