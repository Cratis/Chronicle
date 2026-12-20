<!-- cratis-ai-managed: skills/cratis-modeling-discover-timeline/references/provenance.md -->
# Provenance

This skill uses material from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/`.

| Source | Idea used | Form |
|---|---|---|
| `eventmodeling-workshop-questions` | Which question fits which kind of step: "who" only on an action that changes something, rule and example only on an action that can refuse or branch, data only on inputs, and only origin and "what happens next" on read-only and confirmation screens. A question must be able to change the model. Business wording, not modeling terms. | close adaptation |
| `eventmodeling-workshop-questions` | Pacing: at most two questions per screen, a "what happens next" question for every action, the main path before rules and examples, asking where the story ends and again on the last step, never repeating an answered question, and treating a contradicting answer as a question back. | close adaptation |
| `domain-story` | Retelling a flow as numbered sentences "actor does work object to actor"; actors are roles, work objects are business nouns and never command or event names; one sentence per thing that happens; the sentence for each kind of step; asking for one missing part at a time; never deleting on the strength of a retelling without confirmation. | close adaptation |
| `eventmodeling-brainstorming-events` | Divergent journey (its own timeline) against decision point (a branch in one timeline), with the test question. A story is a journey, not one operation. | close adaptation |
| `eventmodeling-brainstorming-events` | A hand-over from an outside party is a single moment, after which the story continues with the business's own steps; a long run of the outside party's steps is a story of its own. | idea |
| `eventmodeling-brainstorming-events` | A role catalog that records what each role does and what it cannot do, carried here as the actor's Does, Reads and Cannot lines. | idea |
| `eventmodeling-brainstorming-events`, `timeline` | A hotspot is a note beside the facts, never a fact. | idea |
| `eventmodeling-core-rules` | Thinking the work through without software, as the "Without software" sweep lens. Modeling one real case with real values instead of a generic structure. | idea |
| `eventmodeling-interview-protocol` | Not asking what is already answered, and stating assumptions visibly when proceeding without an answer. | idea |
| `summarize` | Document intake: marking each item stated, inferred or assumed, copying thresholds and deadlines word for word with their source, and showing contradictions instead of resolving them. | idea |

An earlier version of this corpus took the divergent-journey, hand-over, hotspot and interview ideas from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: board, chapter, lane, column and node mechanics; the story document format and its drawing; chat snippets and polls; question set-up states for a prototype; "take the most defensible reading and continue" when a retelling leaves something open (this skill records an open question with an owner instead).
