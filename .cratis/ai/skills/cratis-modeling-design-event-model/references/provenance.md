<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/references/provenance.md -->
# Provenance

Parts of this skill adapt work by Martin Dilger and Nebulit GmbH (https://nebulit.de), used with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab0313e1f0d070c6f446b9b19c5890c7b5f423`, skills under `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/`.

## Modeling discipline

| Source skill | Idea used | Used in | Form |
| --- | --- | --- | --- |
| `eventmodeling-core-rules/SKILL.md` (structural constraints, causality) | A command has a single issuer; a flow starts with something seen or an automation; no command directly follows a command | `modeling-discipline.md` rules 1 and 2 | Close adaptation. Adapted: one command may keep several entries when they ask for exactly the same thing, because a screen here may offer the same command from more than one place |
| `eventmodeling-core-rules/SKILL.md` (commands are pure functions of their inputs) | Clock, acting user and tenant are inputs to the decision, never read inside it | `modeling-discipline.md` rule 4 | Idea. Adapted: the values come from the command's trusted context instead of being command fields |
| `eventmodeling-core-rules/SKILL.md` (Concrete Over Generic) | Model the real case with real names and values; generalize only for a product that is itself generic | `modeling-discipline.md` rule 6 | Close adaptation |
| `eventmodeling-orchestrating-event-modeling/SKILL.md` (place in narrative order, never type by type) | Facts, commands and views appear in story order; a view sits right after the fact that first feeds it | `modeling-discipline.md` rule 3 | Close adaptation. Board columns and lanes are not adopted |
| `eventmodeling-orchestrating-event-modeling/SKILL.md` (do not cut corners to save tokens or effort) | Correctness is not optional scope; the "simplify" thought is the signal to do the larger version; a real trade-off goes to the owner | `modeling-discipline.md` rule 12 | Close adaptation |
| `eventmodeling-identifying-outputs/SKILL.md` (screen components, field mappings) | One view per screen component; a homogeneous list is one component; a view is built from the fields shown, never from the screen title; a wide fan-in is checked field by field | `modeling-discipline.md` rule 7 | Close adaptation. Adapted: most screens stay one component and one view |
| `eventmodeling-identifying-outputs/SKILL.md` (dedicated outcome events) | A derived condition someone acts on becomes its own fact; causes are folded into one fact only when they mean the same outcome | `modeling-discipline.md` rule 8 | Close adaptation. Adapted: the fact is recorded by an automation whose command rechecks current state |
| `eventmodeling-information-completeness/SKILL.md` | "Generated" marks where a value starts, never an unknown origin; an unknown origin is a gap | `modeling-discipline.md` rule 5; `SKILL.md` steps 3 and 8 | Close adaptation |
| `apply-feedback/SKILL.md` (feedback never bends the modeling rules) | Classify a comment; a new step is a new slice; edit in place only for wording, one field or an existing rule; check neighbours before duplicating; ask on unclear or opposite comments | `modeling-discipline.md` rule 9 | Close adaptation. Comment handling, slice status and screen markup are not adopted |
| `add-next-slice/SKILL.md` | Derive the next slice from the first unaddressed affordance instead of asking; a wrong guess is cheap; a new screen matches its siblings; report what was chosen and why | `modeling-discipline.md` rule 10 | Close adaptation. Adapted: the owner still agrees the examples |
| `walkthrough/SKILL.md` | The impact walkthrough: every slice a feature needs in run order, marked existing, changed or new; the three-part step sentence; follow the change downstream and upstream; never invent rules; the size limit | `modeling-discipline.md` rule 11 | Close adaptation. The reply format and screen previews are not adopted |

## Carried over from earlier skills

This skill succeeds `cratis-chronicle-event-modeling`, `cratis-screenplay-event-modeling`, `cratis-screenplay-slice-design` and `cratis-screenplay-modeling-lifecycle`. The credits those skills carried for material that lives on here:

| Source skill | Idea used | Used in | Form |
| --- | --- | --- | --- |
| `eventmodeling-information-completeness/SKILL.md`, `eventmodeling-identifying-inputs/SKILL.md` | Every value starts at one named place and is carried by name; a rule's values are input, state or context | `SKILL.md` step 3; `review-one-slice.md` | Idea |
| `eventmodeling-identifying-inputs/SKILL.md` | Per command: who issues it, its inputs, and every way it is refused; person-issued and automation-issued commands told apart | `command-inventory.md` | Idea |
| `eventmodeling-storyboarding-events/SKILL.md`, `eventmodeling-identifying-outputs/SKILL.md` | A field a screen shows names its view and never comes from the command the screen submits; a screen that shows data needs a view | `SKILL.md` step 8; `modeling-discipline.md` rule 2 | Idea |
| `eventmodeling-designing-automation-chains/SKILL.md` | An automation drains a to-do list that facts open and close | `SKILL.md` (Automation) | Idea |
| `eventmodeling-designing-event-models/SKILL.md`, `eventmodeling-slicing-event-models/SKILL.md` | Facts as past-tense business facts; one slice per command, view or automation; a slice depends only on facts produced earlier | `SKILL.md` (How an event model works, Slice kinds, Facts) | Idea |
| `eventmodeling-interview-protocol/SKILL.md` | Ask open questions together, and only what the step needs | `SKILL.md` step 7 | Idea |
| `eventmodeling-core-rules/SKILL.md` (open questions and decided failures) | An undecided point is an open question; a decided refusal is a rule with an example | `SKILL.md` steps 7 and 8; `command-inventory.md` | Idea |

Several of these ideas first entered this corpus from https://github.com/Nebulit-GmbH/agentic-engineer at commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`, by the same authors and under the same consent.

Method lineage: Event Modeling by Adam Dymitruk (eventmodeling.org) and Martin Dilger, *Understanding Eventsourcing*, cited as practice.
