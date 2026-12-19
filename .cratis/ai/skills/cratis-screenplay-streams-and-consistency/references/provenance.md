<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/provenance.md -->
# Provenance

This skill uses material from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

Skill paths below are under `stacks/modeling-kit/templates/.claude/skills/`. The notice is in `LICENSE`, which also carries the TrogonStack/agentskills notice for the ownership interview, the interface inventory, the cross-boundary walkthrough and the event-by-event identity check.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `eventmodeling-optimizing-stream-design` | Decide the identity first, then check every event against it; classify the result; a long history is not in itself a defect. | `references/stream-patterns.md`, Identity and event-membership review, Interpret the evidence | close adaptation |
| `eventmodeling-optimizing-stream-design`, `references/patterns.md` and `references/domain-patterns.md` | The boundary decision tree, the signs that the boundary rather than the volume is wrong, and identity patterns per domain. | `references/stream-patterns.md`, Boundary decision tree, Red flags, Boundary patterns by domain | close adaptation |
| `eventmodeling-core-rules` | Facts are immutable, no calculated events, every command has an explained origin, an open question is not a decided failure, fan-out is a signal, and thinking the work through offline first. | `references/stream-patterns.md`, Core rules that bear on stream design | close adaptation |
| `eventmodeling-applying-conways-law` and its `references/examples.md` | The ownership interview with follow-up triggers, the ownership and interface inventory, the responsibility matrix and ownership timeline, the boundary checklist, and treating a team and its system boundary as one lens. | `references/boundaries.md`, Ownership by design, Ownership interview, Ownership and interface inventory, Responsibility matrix and ownership timeline, Boundary checklist | close adaptation |

An earlier version of this corpus adapted the same material from the authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: stream length thresholds and mandatory archival splits; the "no natural end" red flag, which contradicts long-lived identities; the claim that a team always equals a system, kept here as a hypothesis to test; board lanes, linked copies and the role catalog.
