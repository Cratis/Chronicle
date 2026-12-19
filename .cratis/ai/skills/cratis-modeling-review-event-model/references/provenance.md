<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/provenance.md -->
# Provenance

Parts of this skill adapt work by Martin Dilger and Nebulit GmbH (https://nebulit.de), used with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab0313e1f0d070c6f446b9b19c5890c7b5f423`, skills under `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/`.

| Source skill | Idea used | Used in | Form |
| --- | --- | --- | --- |
| `eventmodeling-core-rules/SKILL.md` (Structural Shapes) | The four connection shapes (bed, left chair, right chair, shelf), their thresholds, which one is always a finding and which are leads, and the rule that the shape names never reach a business reader | `structural-shapes.md` | Close adaptation. The bed counts commands per submission, not per screen, because a screen here may offer several separate actions |
| `eventmodeling-core-rules/SKILL.md` (critic and modeling posture) | A review criticizes and a modeling step builds; the two are never mixed in one pass | `business-review.md` (Posture) | Idea |
| `eventmodeling-validating-event-models-checklist/SKILL.md` (phases 6 and 7) | A fact that seems to span two entities quietly couples them; the structural-shape checks as a separate review phase | `structural-shapes.md` (Shared fact) | Idea. Adapted: a fact that references another entity or feeds several views is not shared |
| `wdyt/SKILL.md` | The business-analyst review: the plain-language rule and its banned terms, the question categories (failure paths, repeats, preconditions, what the person sees, examples, permissions, time and ordering, data completeness, shapes), the plain-language wording of the shape questions, what not to raise, and the summary as business themes | `business-review.md`, the question column of `structural-shapes.md` | Close adaptation. Comments, arrows and chat questions on a board are not adopted; questions go in the review report |
| `stressor-analysis/SKILL.md` | Stressor analysis: wide stressors with at least five external ones, the residue of each as what is left (not the fix), the stressor incidence matrix that exposes hidden coupling, redesign of one cluster at a time as new slices, and validation with fresh stressors | `resilience-review.md` | Close adaptation. The chat loop and board writes are not adopted; proposals are recommendations to the owning skill |

The business-question categories, the critic posture and the stressor method first entered this corpus from https://github.com/Nebulit-GmbH/agentic-engineer at commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`, by the same authors and under the same consent.
