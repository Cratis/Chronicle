<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/provenance.md -->
# Provenance

This skill uses ideas from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `stacks/classic` `build-state-change` and `build-state-view`, closing verification | The slice definition is the source of truth. Every contracted field is accounted for in the code, nothing is in the code that the contract does not state, and every specification has its own passing test. | `references/contract-reconciliation.md`, Reconcile in both directions | idea |
| `shared/skills/request-feedback` | An ambiguity that blocks the work is returned as one specific question that names the element, so the owner can answer without earlier context. | `references/contract-reconciliation.md`, When the evidence conflicts | idea |
| `stacks/classic` `build-automation`; `stacks/modeling-kit` `prototype` | An automation works off a to-do read model of pending work. The scenarios of that list decide how an item gets on and off it, and handling the same trigger again must not issue the command twice. | `references/csharp-reactions.md`, Draining a to-do list; `references/eventual-consistency.md`, A reactor | idea |
| `stacks/kurrent` `build-automation` | When an automation issues one command per item, an item that was already handled must not stop the others. | `references/csharp-reactions.md`, Reactions | idea |

An earlier version of this corpus took the closing-verification and automation ideas from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: `slice.json`, the board, the Slice map and evidence notes; isolating a slice so that it can be deleted; recording assumptions as code comments; swallowing an exception to treat a repeat as handled (here the command decides again and returns a refusal).
