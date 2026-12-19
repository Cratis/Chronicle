<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/provenance.md -->
# Provenance

This skill uses ideas from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `stacks/classic` `build-state-change` and `build-automation` | Tests follow the contract: one per specification, so each rule has its own case. | `SKILL.md`, the rule to commit one spec per uncovered consequential rule | idea |
| `stacks/classic` and `stacks/kurrent` `build-automation` | Handling the same trigger again must not repeat the effect, and a test delivers it again to show that. | `SKILL.md`, Reactor scenario, Redeliver | idea |
| `stacks/classic` `build-state-view` | A view test asserts every contracted field against the expected values, and covers the empty result. | `references/csharp-read-models.md`, the case table | idea |

An earlier version of this corpus took these ideas, and the check that a view's item is removed by its ending event, from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: the stack-specific test fixtures, storyline-derived tests, and tests that set up state by inserting rows.
