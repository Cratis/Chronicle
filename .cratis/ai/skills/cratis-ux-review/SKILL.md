---
name: cratis-ux-review
description: Use before implementation handoff or after a meaningful UI change to judge from rendered captures whether a screen, dialog or short journey lets its user reach a stated goal, rating each finding by severity and routing the fix. Not for implementation correctness (use cratis-code-review), building the fix, proving keyboard or screen-reader behavior, or a WCAG conformance claim.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-ux-review/SKILL.md -->

# Cratis UX review

## Contents

- What a UX review is
- When to use it
- How a review behaves
- Default path
- Severity
- Review catalog
- Remedies to route

## What a UX review is

A screenshot-grounded, severity-rated critique of a rendered UI against a stated user goal. Code that compiles, passes specs and follows the component rules can still have weak hierarchy, a missing empty or error state, unclear copy or inconsistent patterns. This review looks at the result the way the user does.

It reviews; it does not build. Each finding names the smallest change and the skill that owns it; the fix is made there, then the affected captures are retaken here.

## When to use it

| The situation | Use |
| --- | --- |
| A rendered screen, dialog or short journey must work for a stated user goal | This skill |
| Changed code must follow architecture, conventions and decision safety | `cratis-code-review` |
| Keyboard order, focus, accessible names or announcements must be proven | `cratis-components-accessibility`, with a live check from `cratis-specifications-observe-ui` |
| The screen is blank or stale because a request, event or query lost the outcome | `cratis-platform-diagnose-slice` |
| The product needs a palette, brand or visual identity | `cratis-components-theme-application` |
| A finding needs a behavior decision (what should happen, not how it looks) | `cratis-modeling-design-event-model`; this report records it as a question |

This review never claims WCAG conformance: accessibility problems seen in a screenshot are risks, verified elsewhere. A routed skill may sit in another profile (the accessibility and theme skills are in `cratis/components`); when it is not installed, name it in the handoff instead of improvising its steps.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Capture, scoring and reporting use no SDK. For implementation details, see Review-to-implementation handoff in your language reference if present; otherwise route remedies directly to their owners.

## How a review behaves

- **Severity is anchored to the goal.** Without a stated user and goal there is nothing to rate against, so the review stops at intake until both are known. A problem that does not touch the goal rarely exceeds S2.
- **Evidence or UNVERIFIED.** Every finding points at something visible in a named capture, with a region. A claim a screenshot cannot support (focus order, keyboard use, animation, latency, screen-reader output, a measured contrast ratio, a state not captured) is marked **UNVERIFIED** with the check that would settle it, and never counts as a defect. Illegible text is reported as illegible, never guessed.
- **A missing capture is a gap, not a pass.** A state the matrix names but the captures lack is listed as a gap; it is never assumed fine.
- **Project rules win.** The repository's frontend rules, page templates, state conventions, tokens and type scale decide before this skill's checklist. A checklist preference that conflicts with a rule becomes severity 0 or a question for the rule owner; when the rule itself causes the evidenced problem, it is reported as a question about the rule. Judge against the project's templates, tokens and type scale, never against a preferred style.
- **No quota.** Two findings or none is a valid review; padding to a count, or raising severity to look thorough, is a defect of the review.
- **The default capture lane is read-only.** The `browser-operator` can navigate to a preconfigured URL, take a snapshot or screenshot, and close. Do not ask it to resize, emulate a color scheme, switch themes, interact with controls, evaluate scripts or submit. A permit limits what it may do; it does not add tools or make the delegate writable. Follow the `browser` rule, prefer local or staging, and keep secrets out of URLs, artifacts and logs.
- **Capture the effective theme.** The Cratis Components baseline theme follows the browser preference unless overridden by the application or a themed region. A switchable or system-following surface still needs both schemes; arrange them outside the operator lane. A Stage profile pinned to light or dark disables the switcher: mark the opposite scheme inapplicable for that profile, not missing.

## Default path

1. **Intake.** Ask for the user goal and journey: who the user is, what they are trying to finish, and the ordered screens or states. Read the project's frontend rules before judging. Done when the goal, the journey order and the rule files read are written in the report header.
2. **Plan the capture matrix.** Assign every cell of the matrix (see Inputs and captures) that the screen can reach. Done when each cell has a planned capture or is listed as a gap with its reason.
3. **Capture.** Give `browser-operator` the preconfigured URL (including a story URL if used), scope, explicit read-only permit and artifact directory: the `browser` subfolder of the task's folder under `.ai-work`. Ask for the actual viewport, scheme and state, not for the operator to change them. If no operator is available, the main session may use existing authorized browser tools under the `browser` rule; do not install a missing tool. For cells the read-only lane cannot reach, use the alternatives in Inputs and captures. A sign-in, two-factor or CAPTCHA wall stops capture: record `UI UNVERIFIED — needs human sign-in` and review only what was captured. Done when every applicable cell has a capture record or an explicit UNVERIFIED gap and next check.
4. **View every capture** fully before judging. Per screen note the primary action, the visible states and anything illegible. Done when each screen has these notes.
5. **Goal walk.** Walk the journey as the stated user and note where friction, doubt or a dead end appears. Done when each step of the journey has a note, even if the note is "no friction".
6. **Checklist pass.** Run [references/checklist.md](references/checklist.md) screen by screen; read it before the first pass. Done when every question has been asked of every capture it applies to.
7. **Journey pass.** Check consistency across screens, progress visibility, memory load across steps, the worst moment and the final screen. Done when each of the five has a note or a candidate finding.
8. **Calibrate.** Apply the severity scale, merge one issue seen on several screens into one finding listing its occurrences, check each candidate against the project rules, and remove anything without evidence. Done when every remaining finding has a severity, a capture with a region and a basis.
9. **Report and hand off** with [references/report-template.md](references/report-template.md). Done when the report has its header, findings, strengths, UNVERIFIED items and handoff, and up to three priority fixes are stated in chat.
10. **Confirm fixes.** Retake only the affected captures. A fix is confirmed when its after-capture meets the finding's acceptance outcome; otherwise the finding stays open with the new capture as evidence.

## Severity

Rate by impact on the stated goal, how many users meet the problem and whether they meet it repeatedly, following [Nielsen's severity ratings](https://www.nngroup.com/articles/how-to-rate-the-severity-of-usability-problems/).

| Level | Meaning |
| --- | --- |
| S4 | Blocks the goal, risks loss or harm; fix before release |
| S3 | Major friction; many users struggle or abandon |
| S2 | Minor; users recover quickly |
| S1 | Cosmetic polish |
| 0 | Not a defect: an observation, preference or open question |

S3 and S4 need visible evidence and a named basis.

## Review catalog

### Inputs and captures

- **User goal and journey**: who, the task to finish, and the ordered screens or states; required before any rating.
- **Project rules**: frontend rules, page templates, state conventions, tokens and type scale; read before judging, cited as a finding's basis by file and heading.
- **Viewport axis**: plan both 1280×720 and 390×844; record the actual viewport and never use an off-size capture to mark a cell complete.
- **Theme axis**: plan light and dark unless the reviewed surface pins a scheme; record the actual scheme.
- **State axis**: populated, loading, error and field validation, wherever reachable.
- **Empty list cases**: capture a truly empty list (create or other next step) separately from no matches under a filter (clear or change the filter).
- **Access cases**: capture role denial, feature unavailability, operator suspension and record ineligibility separately where applicable; do not infer one from another.
- **Destructive action cases**: capture the confirmation before execution and the visible success afterward separately; a confirmation fixture does not prove the action succeeded.
- **Extra axis**: forced colors, only when the product's users rely on a high-contrast mode; an extra viewport only when the project's rules name one.
- **Default capture source**: a preconfigured read-only URL through `browser-operator` for a state it can already show.
- **Alternate sources**: use a pre-rendered fixture or story for a difficult state or a single component. Use authorized repository automation or supplied captures when the operator cannot set the viewport or scheme, or cannot reach the state. For evidence of a real submission, get captures from a human authorized for that explicitly approved scenario; neither a local URL nor a review request permits submission.
- **Capture record**: screenshot path, URL or story, build, environment, viewport, theme, state, timestamp and correlation ID; artifacts go in the task's `browser` subfolder under `.ai-work`. For any missing field, explicitly record an UNVERIFIED evidence gap rather than inventing it.
- **Gap**: an applicable cell without a matching capture, listed as UNVERIFIED with its reason and the check needed. List genuinely unreachable cells as inapplicable, with the reason.
- **Sign-in marker**: `UI UNVERIFIED — needs human sign-in` when a sign-in, two-factor or CAPTCHA wall stops capture.

### Evidence markers

- **Region**: where in the named capture the evidence sits; always present.
- **Locator**: a DOM locator, only when verified in the DOM.
- **UNVERIFIED**: a claim screenshots cannot settle, with the check that would; never a defect.
- **Illegible**: text that cannot be read in the capture; reported as such.

### Passes

All questions are in the checklist reference.

- **Ten heuristics**: Nielsen's usability heuristics as task questions, cited by number.
- **Hierarchy**: one distinct primary action per view, headings that say where the user is, the primary action reachable on a phone.
- **Density**: scannable tables and forms on desktop, deliberate collapse or scroll on a phone, separated touch targets.
- **Consistency**: Cratis Components controls or project templates rather than lookalikes, project tokens in both themes, one term per concept.
- **States**: visible loading, a next step suited to true or filtered emptiness, recoverable errors and textual field validation; distinct access reasons, destructive confirmation and visible outcome.
- **Accessibility risks**: apparent low contrast, color-only meaning, missing visible labels, small targets; reported as risks with their verification.
- **Copy**: buttons that say what they do, errors that say what happened and how to fix it, plain front-loaded wording, honest consequences, calm tone, built-in labels in the product's language.
- **Rule cross-check**: each candidate finding against the project rules before reporting.
- **Journey**: consistency across screens, progress visibility, memory load across steps, the worst moment and the final screen.

### Report parts

The report template holds the shapes.

- **Header**: goal and user, rules read, captures reviewed, gaps, items not assessable from screenshots.
- **Finding `F-nn`**: severity, evidence, observation, impact on the task, basis, smallest recommendation, observable acceptance outcome, confidence; one issue per finding.
- **Strength `P-nn`**: evidence and why to keep it; never added to balance findings.
- **UNVERIFIED `U-nn`**: the claim and the check that settles it.
- **Preference**: a severity-0 observation or rule disagreement, with the owner who decides.
- **Handoff**: confirmed defects S4 to S1 with affected components and acceptance, preferences, verification requests, and the after-captures to retake.

## Remedies to route

Recommend the smallest change: a copy edit, an existing component option, a template or a token before a new component or layout. Hand the fix to its owner for SDK details; never implement it here. UI gates explain or withhold actions; the server still enforces availability, authorization and eligibility.

| Visible finding | Smallest Cratis remedy | Owner |
| --- | --- | --- |
| A destructive action runs without a decision | The shared confirmation dialog; in a command dialog or stepper, guard execution until the user confirms | `cratis-components-coordinate-feedback`, `cratis-components-submit-form` |
| Long work shows no progress | The shared busy indicator for blocking work; a button's loading state for a quick command | `cratis-components-coordinate-feedback`, `cratis-components-choose-control` |
| A command's outcome outside a dialog is invisible | A notification based on the command result | `cratis-components-coordinate-feedback` |
| Validation shown by color alone, far from the field or not at all | Field-level text and the form's validation announcement; for a standalone control, an invalid state with a visible message | `cratis-components-submit-form`, `cratis-components-choose-control` |
| Dialog buttons say "OK" where the action has a name | Name the action on the command or custom dialog button; for a shared confirmation with generic buttons, name it in the title and message. Change shared labels only for application-wide wording | `cratis-components-submit-form`, `cratis-components-coordinate-feedback` |
| A list is blank while loading, failing, denied or empty | Use the data page or query table's distinct status messages, including no data versus no filter matches | `cratis-components-display-list` |
| A lookup shows nothing while searching or when nothing matches | A lookup control with distinct loading and no-match messages | `cratis-components-choose-control` |
| A table clips or overlaps on a phone | The table's card layout below its breakpoint | `cratis-components-display-list` |
| A region is blank while content loads | A skeleton for a known layout; a spinner for indeterminate work or progress bar for measurable work | `cratis-components-choose-control` |
| A status or error sentence is missing or unstyled | An inline message with the appropriate severity | `cratis-components-choose-control` |
| A render failure wipes the screen | A boundary around the affected region with a helpful fallback and a recovery action | `cratis-components-choose-control` |
| The user cannot tell where they are | A visible page title and breadcrumbs for depth | `cratis-components-choose-control` |
| Primary, secondary and destructive actions look alike | Distinguish button emphasis and give destructive actions a critical tone | `cratis-components-choose-control` |
| An icon-only action leaves its meaning to guesswork | Prefer a visible action label. If space forbids it, use Cratis IconButton with an accessible name. A tooltip is optional description, never the name | `cratis-components-choose-control`, `cratis-components-accessibility` |
| A multi-step task hides progress | A command stepper, in a dialog only when the journey belongs in one | `cratis-components-submit-form` |
| A hand-rolled lookalike replaces a standard control | The Cratis Components control | `cratis-components-choose-control` |
| An unavailable feature or operator suspension is presented as a permission problem | Use the server-backed availability gate with distinct unavailable and suspended content where the distinction helps the user | `cratis-arc-react-bind-slice` |
| A signed-in user is offered an action their role cannot use | Use the identity gate and a distinct denied state; do not use feature availability as a substitute for authorization | `cratis-arc-react-bind-slice`, `cratis-arc-authorize-request` |
| An action is offered for an ineligible record | Consume the server's record eligibility decision rather than reimplementing it in the UI | `cratis-arc-react-bind-slice` |
| Built-in dialog, table, paginator or stepper labels are in the wrong language | Localize the component provider's built-in labels | `cratis-components-accessibility` |
| Notification chrome or toast copy is in the wrong language | The provider names only the notification region and dismiss control; localize toast content where it is dispatched | `cratis-components-accessibility`, `cratis-components-coordinate-feedback` |
| Off-token color, a broken dark theme or apparent low contrast | Use theme tokens with scheme-specific values before styling individual component parts; measure contrast before reporting a failure | `cratis-components-theme-application` |
| Focus, keyboard, accessible names or announcements are in doubt | Verification, not a screenshot finding | `cratis-components-accessibility`, `cratis-specifications-observe-ui` |
| Behavior belongs in a view model rather than the component | A view model | `cratis-arc-react-separate-view-model` |

The checklist adapts [Nielsen's usability heuristics](https://www.nngroup.com/articles/ten-usability-heuristics/) with original wording; the evidence rule, journey review and severity structure adapt ideas from a third-party MIT-licensed skill (notice in `LICENSE`).
