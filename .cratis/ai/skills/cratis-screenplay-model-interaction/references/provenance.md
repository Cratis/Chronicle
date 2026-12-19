<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/provenance.md -->
# Provenance

This skill uses material from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them. The notice is in this skill's `LICENSE`.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/`. All of the material is used in `references/screen-design.md`.

| Source | Idea used | Form |
|---|---|---|
| `experience-model` | Sorting what happens on a screen around the slice's command: pre is what the person does to supply the inputs, the slice is the submission and is modeled once, post is only what follows. The test question "does the command need this to have happened first?". The reading of a view slice, which has no submission. | close adaptation |
| `experience-model` | One result per step: one screen over one view, seen from the question the person has; a submission step shows no view; navigation to a single-record screen hands over the identifying value, which is one the slice already has. | close adaptation |
| `experience-model` | Steps are presentation only, never business rules. Add only the step the request names; list a further screen for the person to pick. No state before the step that leads to it. | close adaptation |
| `eventmodeling-storyboarding-events` | Telling the flow from one actor's perspective: "whose turn is it in the story?", changing actor only at a real hand-off, and no screen per role for symmetry. | close adaptation |
| `eventmodeling-storyboarding-events` | The common patterns input screen, status screen and error state (the command is refused, no fact is recorded, the person is told why and can retry or take another action). | close adaptation |
| `eventmodeling-storyboarding-events`, `storyboard`, `html-screen` | Every value a screen displays or captures names its source: a view for displayed data, an input, or a value the system supplies. A value with no source is a gap in the model. | close adaptation |
| `storyboard` | Planning every screen of a flow before building any, with a short description per screen. | idea |
| `html-screen` | Reading the existing screen before changing it, changing only what was asked and keeping the rest. | idea |
| `eventmodeling-identifying-outputs` | The list view among its common patterns, as the starting point for the list screen pattern. | idea |

## Credits carried over from earlier skills

This skill is the successor of three earlier skills in this corpus: `cratis-screenplay-read-surface`, `cratis-screenplay-ui-composition` and `cratis-arc-react-page`. They took the ideas below from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent. Skill paths are relative to `.claude/skills/`.

| Earlier skill | Source | Idea used |
|---|---|---|
| `cratis-screenplay-read-surface` | `eventmodeling-storyboarding-events`, "Common Patterns" | Input screen, status screen and error state, mapped to `screen`, `data`, `action` and a refusal specification. |
| `cratis-screenplay-ui-composition` | `storyboard` | Planning every screen of the flow before building any. |
| `cratis-screenplay-ui-composition` | `html-screen` | Reading the existing screen first and changing only what was asked. |
| `cratis-screenplay-ui-composition` | `eventmodeling-storyboarding-events`, `storyboard` | Every displayed or captured value has a named source. |
| `cratis-screenplay-ui-composition` | `storyboard-screen` | A short description per screen. |
| `cratis-arc-react-page` | `html-screen`, `eventmodeling-storyboarding-events` | Every displayed value has a named origin. |
| `cratis-arc-react-page` | `eventmodeling-storyboarding-events`, `discover-storyboard` | Designing the alternative states of a screen, here the empty list and the refusal. |

`cratis-arc-react-page` also credited the Eventmodelers Build-Kits skills `build-state-change` and `build-state-view` for page composition and for checking an implementation against its source of truth. That material is about the React page, not about modeling a screen, and is not used in this skill.

## Not adopted

- Board mechanics: chapters, lanes, columns, one screen per column, cells, nodes, marks, linked copies and the tools that read and write them.
- The catalog of interaction kinds and its command and event titles. Screenplay has its own interactions, listed in `SKILL.md`.
- Drawn screens: HTML pages, wireframe sketches, the grid description language, CSS frameworks and mandatory rendering. Screenplay screens are declarative and a renderer draws them.
- Breaking a screen with several areas into one copy per view. Which views a screen needs is decided in `cratis-modeling-design-event-model`.
- The timeline view and processor decision patterns. They belong to view design and automation, which other skills own.
- A confirmation screen as a fixed part of the input screen pattern. This skill names where the person lands after success and adds a confirmation only when the request names one.
