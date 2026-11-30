---
name: cratis-ux-review
description: Use when rendered captures are available for reviewing a screen, dialog or short journey. Not for reviewing implementation correctness (use cratis-code-review).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-ux-review/SKILL.md -->

# Cratis UX review

A screenshot-grounded, severity-rated critique of a rendered UI against a stated user goal. Code that compiles, passes specs and follows the component rules can still have weak hierarchy, a missing empty or error state, unclear copy or inconsistent patterns. This skill looks at the result the way the user does.

It reviews; it does not build. Follow the repository’s frontend rules: use `cratis-arc-react-bind-slice` for page bindings or `cratis-arc-react-separate-view-model` for behavior (both in `cratis/arc/react`), and `cratis-components-theme-application` from `cratis/components` for theming. Return here for after-captures.

## Boundaries

- Not a WCAG conformance claim. Accessibility risks seen in screenshots are reported as risks; keyboard, focus order, screen-reader names and measured contrast are verified separately (`cratis-components-accessibility` from `cratis/components`, a contrast checker or a DOM check) and otherwise marked UNVERIFIED.
- Not a behavior specification. A finding that needs a behavior decision goes back to the model or the specs, not into this report.
- Not request or data debugging. A screen that is blank because a request failed is a defect to hand to debugging, not a UX finding.
- Not a visual-identity exercise. Judge the screen against the project's templates, tokens and type scale, never against a preferred style.

Before review, use the [capture contract](references/capture-contract.md) to record the user goal, project rules, expected states and any capture gaps.

## Evidence rule

Every finding points at something visible in a named capture, with a region. No inferred behavior is stated as fact. A claim that screenshots cannot support (focus order, keyboard use, animation, latency, screen-reader output, a measured contrast ratio, behavior on a state not captured) is marked **UNVERIFIED** with the check that would settle it. UNVERIFIED items are never counted as defects. Illegible text is reported as illegible, never guessed. When a locator was verified in the DOM, add it to the evidence; otherwise omit it.

## Workflow

1. **Intake**: confirm goal, journey order and project rules; confirm the capture matrix and list gaps.
2. **View every capture** fully before judging. Per screen note the primary action, the visible states and anything illegible.
3. **Goal walk**: walk the journey as the stated user. Note where friction, doubt or a dead end appears. A problem that does not touch the goal rarely exceeds S2.
4. **Checklist pass**: run [references/checklist.md](references/checklist.md) screen by screen. It holds the ten Nielsen heuristics as task questions and the Cratis passes for hierarchy, density, consistency, states, accessibility risks and copy. Read it before the first pass.
5. **Journey pass**: consistency across screens, progress visibility, memory load across steps, and the worst moment plus the final screen.
6. **Calibrate**: apply the severity scale, merge the same issue seen on several screens into one finding that lists its occurrences, and remove anything without evidence.
7. **Report** using [references/report-template.md](references/report-template.md): findings, strengths, UNVERIFIED items and the handoff.

## Severity

Rate by impact on the stated goal, how many users meet it and whether they meet it repeatedly, following [Nielsen's severity ratings](https://www.nngroup.com/articles/how-to-rate-the-severity-of-usability-problems/).

| Level | Meaning |
| --- | --- |
| S4 | Blocks the goal, risks loss or harm; fix before release |
| S3 | Major friction; many users struggle or abandon |
| S2 | Minor; users recover quickly |
| S1 | Cosmetic polish |
| 0 | Not a defect: an observation, preference or open question |

S3 and S4 need visible evidence and a named basis. Never raise severity to look thorough.

## Handoff

Use the [report template](references/report-template.md) after the review. It
separates confirmed findings, preferences, strengths and verification requests.
Recommend the smallest change allowed by the project’s frontend rules. Re-run
only the affected captures and confirm each fix against its acceptance outcome.

The checklist adapts [Nielsen’s usability heuristics](https://www.nngroup.com/articles/ten-usability-heuristics/)
and ideas from `EliaAlberti/ux-audit-skill` (MIT; see `LICENSE`).
