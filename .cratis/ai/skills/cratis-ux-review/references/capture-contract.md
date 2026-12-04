<!-- cratis-ai-managed: skills/cratis-ux-review/references/capture-contract.md -->
# UX capture contract

## Input contract

Ask for what is missing and stop until the goal is known; severity is anchored to it.

1. **User goal and journey**: who the user is, what they are trying to finish, and the ordered screens or states of the journey.
2. **Project rules**: the repository's frontend rules, page templates, state conventions, tokens and type scale. Read them before judging. Project rules win over this skill (see below).
3. **Captures** from the browser operator. Hand it the URL or story, permitted
   actions, scope and artifact directory. The main session does not drive the
   browser. If there is no authorized operator, ask for captures and mark
   missing states UNVERIFIED.

Capture matrix:

| Axis | Values |
| --- | --- |
| Viewport | 1280×720 and 390×844 |
| Theme | light and dark |
| State | populated, empty, loading, error and validation, where the screen can reach them |

Each capture records URL or story, build, viewport, theme, state and timestamp, and is saved under the task’s ignored browser artifact directory. Use a local or staging copy; make no production writes and keep secrets and tokens out of captures, URLs and logs. A sign-in wall stops the run: record `UI UNVERIFIED — needs human sign-in` and review only what was captured.

A state the matrix names but the captures lack is listed as a gap, never assumed fine.
