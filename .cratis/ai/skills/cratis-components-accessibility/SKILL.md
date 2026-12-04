---
name: cratis-components-accessibility
description: Use when fixing Cratis Components focus, keyboard activation, accessible names or field error announcements. Not for visual theming (use cratis-components-theme-application).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-components-accessibility/SKILL.md -->

# Make a Components interaction accessible

Start with the built-in controls under `CratisComponentsProvider`. Use their behavior props for accessible names and state and their documented parts for styling. Do not nest a second modal or keyboard handler that manages the same controls: one surface needs one focus and selection owner.

1. Name the actual control. Put a field's visible name in `title` for a built-in command field. Give icon-only controls a name and keep redundant icons hidden (`aria-hidden="true"`). `Dropdown` forwards the ID and accessible name to its trigger; a regular single-select uses a button, whereas a filtered one uses a combobox. Query the visible control by its actual role and name. `DatePickerInput` is segmented: use `aria-label` or `aria-labelledby` on the group, not an external `htmlFor` expecting a text input.

```tsx
<label htmlFor="advisory-role">Advisory role</label>
<Dropdown id="advisory-role" options={roles} value={role} onChange={setRole}
    aria-describedby="role-help" />
<p id="role-help">Choose one advisory role.</p>
```

2. Check the keyboard path. For ordinary dialogs, leave initial focus to the component (the predefined footer defaults to confirm). Tab through the actions and fields, verify Escape and backdrop behavior with the configured dismissal props, and verify focus returns to the opener. While a dialog is busy, the body is inert and dismissal is blocked. Use one focusable child for `Tooltip` so hover and focus describe the same control. When using several `RadioButtonField`s for the same property, give them the same `name` for native arrow-key navigation.
3. Submit a form that passes client validation but is rejected by the server. Inspect the focused control's accessible description. Built-in command fields using shared field accessibility add a hidden error description and merge it with the supplied `aria-describedby`. Leave the visible Arc errors in place; do not wire the same error into a second description or announcement.

## Choose this when confirmation is irreversible or destructive

Set `initialFocus={DialogInitialFocus.Cancel}` on the dialog so a second Enter aimed at the opener does not immediately confirm. Import `DialogInitialFocus` from `@cratis/components/Dialogs`. `Cancel` falls back to the title when there is no predefined dismissing button. Set `DialogInitialFocus.Content` directly when focus belongs on the title, not on an action. Open with the keyboard and verify that a separate, deliberate confirmation is needed. Use `cratis-components-coordinate-feedback` for shared confirmation setup.

Read [Control labels](references/control-labels.md) when localizing built-in action names or labeling an internal control. For query states, recovery and drill-ins, read [Focus and announcements](references/focus-and-announcements.md).

Verify keyboard order, initial focus, focus restoration, descriptions, and announcements in the application's supported browsers and assistive technologies. An automated scan cannot certify those workflows or the product's conformance.
