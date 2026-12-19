<!-- cratis-ai-managed: skills/cratis-event-model-diagram/references/provenance.md -->
# Provenance

This skill uses material from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

Skill paths below are under `stacks/modeling-kit/templates/.claude/skills/`. The notice is in `LICENSE`.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `eventmodeling-core-rules`, Connections Read Forward and Updating a Read Model That Already Feeds a Screen | Every connection points to a later position, never back. When a later event changes what an earlier read model shows, the read model is drawn again after that event instead of drawing an arrow back. Elements that belong together sit next to each other, and a frame is inserted beside a taken place rather than wired across a gap. | `references/frame-patterns.md`, Connections read forward | close adaptation |
| `detect-model-drift` | The last recorded state of the artifact is the baseline, and the commits since then are walked one by one, oldest first, rather than judged from the net difference. | `SKILL.md`, Default path step 6 | idea |

An earlier version of this corpus took the connection rules from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: board columns, cells, linked copies and `link_element`; the analysis-history note as the place the baseline is stored (here it is the last commit that touched the diagram).
