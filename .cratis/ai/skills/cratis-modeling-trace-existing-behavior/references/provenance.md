<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/provenance.md -->
# Provenance

The practices below come from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`; https://nebulit.de), used with the explicit consent of Martin Dilger and Nebulit GmbH. They are expressed here in Screenplay, Chronicle and Arc terms; the upstream board, chat and build-kit mechanics are not used. The notice is in `LICENSE`.

| Source (upstream skill path) | Idea used | Where | Form |
| --- | --- | --- | --- |
| `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/analyze-code-base/SKILL.md` | The five lenses (entry points, persistence writes, tests, user interface, documents), with entry points and persistence writes read hardest, tests as vocabulary only and documents trusted least on current behavior | `reading-lenses.md`, The five lenses | close adaptation |
| same | Mapping from a code construct to a candidate slice, including read-only rows as reference data | `reading-lenses.md`, From code to candidate slices | close adaptation |
| same | Progressive passes: every area at a high level first, then one area per pass chosen by the person; the depth table; an area is a journey, not an operation; ask only what the code cannot tell, proposing first | `reading-lenses.md`, Progressive passes | close adaptation |
| same | The person outranks the code, with the code's behavior kept as a decision | `reading-lenses.md`, The person outranks the code | close adaptation |
| same | Decision records as table rows written in the same pass, the kinds to record and who settled each | `reading-lenses.md`, Decision records | close adaptation |
| same | Re-read only what changed since the recorded revision; an earlier answer still holds | `resuming-a-trace.md` | idea |
| `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/detect-model-drift/SKILL.md` | Only changes since the baseline count; behavior files sorted from noise per file; one difference is one finding listing its chain; a change toward the model is no finding; a model change lists every screen that shows or submits the changed value; the baseline moves only when every finding is decided, a declined finding included | `resuming-a-trace.md`, Findings on a later pass against an accepted model | close adaptation |
| `eventmodelers-cli/extensions/vibe/skills/vibe-translate/SKILL.md` | The same baseline rules, for code written outside the model | `resuming-a-trace.md`, same section | idea |

Not taken from `detect-model-drift`: its default of updating the model to match the code. Here a difference does not decide which side changes; the model owner does.

This skill succeeds the earlier `cratis-screenplay-legacy-extraction` and `cratis-screenplay-reverse-engineering` skills, whose credits to Martin Dilger and Nebulit GmbH it carries forward.
