<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/references/provenance.md -->
# Provenance

This skill uses material from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/`.

| Source | Idea used | Form |
|---|---|---|
| `eventmodeling-designing-automation-chains` | An automation drains a to-do list: a fact opens the item and a fact closes it. Narrowed here to work that stays pending over time. Used in `references/to-do-lists.md`, "The shape". | close adaptation |
| `eventmodeling-designing-automation-chains` | Membership in the list is the pending state, with no status field; a consumer that needs a status reads a different read model. | close adaptation |
| `eventmodeling-designing-automation-chains` | Every field of the to-do item has a known source and states whether it is one value or a list. | close adaptation |
| `eventmodeling-designing-automation-chains` | A second automation only for a second decision; a stage that restates the first fact is redundant, and a `...Synced` name is the sign. | close adaptation |
| `eventmodeling-designing-automation-chains` | An outside event never drives local work directly; it is translated into an internal fact first, and that translation is never closed by its own fact. | idea |

An earlier version of this corpus adapted the same practices in `cratis-screenplay-automations-and-translations` from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

The recheck of current state by the command, the waits and deadlines table and the Screenplay example are Cratis material.

Not adopted:

- Board, column, lane and connection mechanics, and the rule that the to-do read model sits one column before its automation.
- A to-do list for the translation step. In Screenplay the capture or reaction in the `Translate` slice is the translation, so it needs no pending view.
- A mandatory translation automation with its own command. A capture or a reaction in a `Translate` slice does that work.
- "Every trigger is an event". Screenplay also has clock and application triggers.
- "Default gracefully" for missing data. This skill never fabricates a default.
