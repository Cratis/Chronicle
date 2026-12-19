<!-- cratis-ai-managed: skills/cratis-screenplay-handoff-slice/references/provenance.md -->
# Provenance

This skill uses ideas from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

Skill paths below are under `stacks/modeling-kit/templates/.claude/skills/`.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `eventmodeling-orchestrating-event-modeling`, `references/project-planning-with-event-modeling.md` | Estimate by counting slices and measuring throughput from slices already completed, instead of estimating each feature. | `references/ordering.md`, Count and estimate | idea |
| same | Count only slice work, and budget other work separately. | `references/ordering.md`, Count and estimate | idea |
| same | Dependencies between slices decide what can run in parallel, and settled contracts are what let work proceed in parallel. | `references/ordering.md`, Build the waves | idea |
| same | Capacity is per team, so the plan follows the load on each owner and not the total divided by headcount. | `references/ordering.md`, Count and estimate | idea |

An earlier version of this corpus took the same ideas from the authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: the flat cost curve claim, sprint velocity figures and the planning spreadsheet, weighting by complexity class, and the board status vocabulary.
