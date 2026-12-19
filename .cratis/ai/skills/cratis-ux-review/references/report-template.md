<!-- cratis-ai-managed: skills/cratis-ux-review/references/report-template.md -->
# Report template

Write the report in the task's folder under `.ai-work` unless the user names a location. Keep it short enough to act on. Capture names, regions and locators in the examples are illustrative.

## Header

- **Goal, user and journey**: the stated goal, who is pursuing it and the screens or states in order.
- **Project rules read**: the files consulted.
- **Captures reviewed**: table columns are screenshot path, URL or story, build, environment, viewport, theme, state, timestamp and correlation ID. Mark unknown fields as UNVERIFIED evidence gaps; never fill them by inference. Keep secrets out of the record.
- **Gaps**: applicable matrix cells without a matching capture and missing record fields, with the reason and the check needed. List inapplicable cells separately with the reason.
- **Not assessable from screenshots**: the items marked UNVERIFIED below, collected.

## Finding

```markdown
### F-01 · S3 · Short title
- **Evidence**: capture `checkout-populated-1280-light.png`, region: order summary, lower right. Locator: `[data-testid=order-total]` (only when verified in the DOM).
- **Observation**: what is visible, without interpretation.
- **Impact on the task**: how this slows, misleads or blocks the user's goal.
- **Basis**: Nielsen heuristic 5 (error prevention), or the project rule by file and heading.
- **Recommendation**: the smallest change that uses an existing component, template or token.
- **Acceptance**: an observable outcome in a named capture, for example "the delete dialog shows the affected record and a visually distinct destructive action at both viewports".
- **Confidence**: high | medium | low, with the reason when not high.
```

Rules for findings:

- One issue per finding; merge repeats across screens and list each capture.
- If a checklist preference conflicts with a project rule, record it as severity 0 or a question for the owner, with evidence; do not file it as a defect.
- Prefer a copy edit, existing prop, template or token before changing the layout or introducing a component; a recommendation never contradicts a project rule.
- If following the rule causes the evidenced problem, report the capture and impact as a question for the rule owner, not an implementation defect.
- Report no more findings than the evidence warrants; zero is valid.
- An acceptance outcome that nobody could observe in a capture is rewritten until someone could.

## Strengths

```markdown
### P-01 · What works
- **Evidence**: capture and region.
- **Keep because**: the heuristic or project rule it satisfies.
```

List strengths separately from findings. Do not add strengths to balance the findings.

## UNVERIFIED

```markdown
- **U-01**: Focus order in the create dialog. Not visible in a screenshot. Verify by tabbing through the dialog with a live check from `cratis-specifications-observe-ui`; see `cratis-components-accessibility` (in the `cratis/components` profile).
```

Each item names the claim and the check that would settle it. These are never defects until verified.

## Handoff

1. **Confirmed defects**, ordered S4 to S1. For each: id, severity, affected components (the Cratis Components control, template or page), the acceptance outcome and the after-capture needed to confirm it.
2. **Preferences**: severity 0 observations and rule disagreements, with the owner who decides.
3. **Verification requests**: each UNVERIFIED item with the check, who can run it and the capture or DOM evidence expected.
4. **After-captures**: a list of captures (URL or story, environment, viewport, theme, state) to retake after fixes, with the same record fields as the originals. Each fix is confirmed only when its after-capture meets the finding's acceptance outcome.

Close with up to three highest-priority fixes in chat, if any. Do not open issues or tickets unless asked.
