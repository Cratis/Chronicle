<!-- cratis-ai-managed: skills/cratis-screenplay-recover-intent/references/provenance.md -->
# Provenance

The practices below come from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`; https://nebulit.de), used with the explicit consent of Martin Dilger and Nebulit GmbH. They are expressed here as evidence for a Screenplay candidate; the upstream board, screen-upload and build-kit mechanics are not used. The notice is in `LICENSE`.

| Source (upstream skill path) | Idea used | Where | Form |
| --- | --- | --- | --- |
| `eventmodelers-cli/stacks/modeling-kit/templates/.claude/skills/discover-storyboard/SKILL.md` | Start at the entry and reach each later state by an action; walk one state at a time | `running-system.md`, Bounded live walk | close adaptation |
| same | The order of what to do next (main sections, the main action, a form with example values, the state that follows) and the skip list (sign-out, external links, destructive actions, administration) | `running-system.md`, Bounded live walk | close adaptation |
| same | Describe each state three ways: what it shows, how the person got there, what can be done from it, phrased as intent | `running-system.md`, Bounded live walk | close adaptation |
| same | Capture before and after states; what counts as a new state; one page of a paged list; systematic, not exhaustive | `running-system.md`, Bounded live walk | close adaptation |
| same | Group the states into journeys of three to twelve; a failed state does not end the walk; a closing account of what was walked | `running-system.md`, Bounded live walk | close adaptation |
| same | A budget of states and stopping when no new state appears | `running-system.md`, Bounded live walk; `SKILL.md`, Safety and authority | idea |

Not taken from `discover-storyboard`: stopping the whole task when no browser tool is available (here it blocks only this evidence source), filling in credentials seen in an address (never guessed or reused here), rebuilding each page as markup (a reconstruction is not evidence), and sign-in or form submission without approval.

This skill succeeds the earlier `cratis-screenplay-legacy-extraction` skill, whose credit to Martin Dilger and Nebulit GmbH it carries forward.
