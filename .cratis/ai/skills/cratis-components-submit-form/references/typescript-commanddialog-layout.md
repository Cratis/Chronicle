<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript-commanddialog-layout.md -->
# Stepper layout and dialog presentation in TypeScript


## Stepper layout and styling

Both steppers take these options:

| Option | Default | Use |
| --- | --- | --- |
| `linear` | `true` | `false` lets the user jump to any step from its header; moving forward from a step with field errors is still refused; going back is allowed |
| `orientation` | `horizontal` | `vertical` stacks the step list beside the panels |
| `headerPosition` | `top` | `bottom` puts the step list under the panels |
| `start`, `end` | none | Content before and after the step list |
| `onChangeStep` | none | Receives `{ index }` when the active step changes |
| `pt` | none | Attributes for one part of the stepper, such as a class name |
| `unstyled` | `false` | Drops the built-in styling so `pt` carries all of it |

The `pt` parts are `root`, `list`, `step`, `header`, `number`, `title`, `separator`, `panels` and `panel`. On `StepperCommandDialog`, `pt` styles the stepper; style the surrounding dialog with `dialogClassName` and `dialogPt`.

Each part renders a `data-part` attribute with its name, so a stylesheet can select `[data-part="header"]` without `pt`. State is exposed as attributes that are present only while true:

| Attribute | On | Present while |
| --- | --- | --- |
| `data-selected` | `step`, `header`, `number`, `title`, `panel` | The step is the active one |
| `data-visited` | `step`, `header`, `number`, `title`, `separator`, `panel` | The user has been on the step |
| `data-invalid` | `step`, `header`, `number`, `title`, `separator`, `panel` | The step shows field errors; on `root`, `list` and `panels`, while any step does |
| `data-busy` | Every part | The stepper is busy |
| `data-disabled` | `header` | The header cannot be used to jump |

The root also carries `data-orientation`. The active header has `aria-current`, and each panel is named for assistive technology by its step's `header`, so give every step a distinct, readable header.

## Controlled visibility

Without `useDialog` nothing closes the dialog. Render it conditionally and close it yourself:

```tsx
{renaming && (
    <CommandDialog<RenameSite> command={RenameSite} title="Rename site" initialValues={{ siteId, name }}
        onSuccess={() => setRenaming(false)} onCancel={() => setRenaming(false)}>
        <InputTextField<RenameSite> value={site => site.name} title="Name" />
    </CommandDialog>
)}
```

Conditional rendering gives a fresh form per opening; keeping it mounted and toggling `visible` keeps typed values across a cancel.

## Layout, footer and announcements

- **Columns:** wrap fields in `CommandDialog.Column` inside your own grid or flex container. In a dialog a column is only a vertical stack of its fields; the form's automatic side-by-side row applies to direct children of `CommandForm` alone. Fields inside still bind.
- **Footer:** `buttons={DialogButtons.YesNo}` relabels the predefined footer; custom footer content does not run the command, and `buttons={null}` removes it. Both custom and no footer turn off X, Escape and backdrop dismissal unless you set `dismissable`.
- **Validation announcement (`CommandDialog` only; the steppers have no such option):** `validationAnnouncement={results => …}` receives the refused validation results and returns the text a screen reader announces when an execution is refused for validation; the built-in text is English.
- **Values from the caller:** use `initialValues` for seeds and `currentValues` for a reactive overlay; `AutoCommandFields` inside a `CommandDialog` follows the dialog's own `currentValues`.
