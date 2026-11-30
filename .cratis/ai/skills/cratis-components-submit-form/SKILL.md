---
name: cratis-components-submit-form
description: Use when binding typed fields to a generated command in a create or edit dialog and submitting it on OK. Not for a yes/no confirmation (use cratis-components-coordinate-feedback).
compatibility: Requires @cratis/components, @cratis/arc.react and @cratis/fundamentals.
---
<!-- cratis-ai-managed: skills/cratis-components-submit-form/SKILL.md -->

# Open a dialog to register an author

Default to one `CommandDialog` for a short submission. Bind the state change's input to the generated command. Submitting requests the change; it does not prove that an event committed.

1. Under the app's `Arc` and `CratisComponentsProvider`, use the generated command from the app's proxy tree. For the generated `id: Guid`, call `Guid.create()`. Use `initialValues` for the ID the reader doesn't type. Bind the Name field directly to the command property.

```tsx
import { useState } from 'react';
import { CommandDialog } from '@cratis/components/CommandDialog';
import { InputTextField } from '@cratis/components/CommandForm';
import { Guid } from '@cratis/fundamentals';
import { RegisterAuthor } from '../../../generated/Features/Authors/Registration/RegisterAuthor';

export function AddAuthor() {
    const [initialValues] = useState(() => ({ id: Guid.create() }));
    return <CommandDialog<RegisterAuthor> command={RegisterAuthor} title="Add author"
        okLabel="Add" initialValues={initialValues}>
        <InputTextField<RegisterAuthor> value={author => author.name} title="Name" />
    </CommandDialog>;
}
```

2. Open that dialog from the owning screen. Render the component returned by `useDialog` once, beside the button. `useDialog` supplies this custom dialog's context. To also offer the shared confirmation and busy dialogs, [register DialogComponents](../cratis-components-coordinate-feedback/SKILL.md) in `App.tsx`.

```tsx
import { useDialog } from '@cratis/arc.react/dialogs';
import { AddAuthor } from './AddAuthor';

export function AddAuthorButton() {
    const [Dialog, show] = useDialog(AddAuthor);
    return <><button type="button" onClick={() => void show()}>Add author</button><Dialog /></>;
}
```

3. Render `AddAuthorButton` beside the list, independent of row selection. Add no submit handler. OK runs the command. The dialog stays open on failure so the reader can correct the name; keep both field errors and the form summary visible.

Choose this when one command genuinely needs several stages: use `StepperCommandDialog`. Import `{ StepperCommandDialog, StepperPanel }` from `@cratis/components/CommandDialog`. Replace both `CommandDialog` tags with `StepperCommandDialog`, and wrap each field group with `<StepperPanel header="Author details">…</StepperPanel>` using a distinct header per step. Next and Previous move between panels without executing; the final Submit runs the command only after validation across all steps. Verify that returning to fix a required field on an earlier step preserves the other inputs and enables one final submission.

Choose this when editing a selected item: pass the selected ID and name to `show({ id, name })`. In the edit dialog component, which receives those values as props, capture that opening's snapshot with `const [initialValues] = useState(() => ({ id, name }));`. Pass it to `CommandDialog` as above. `useDialog` unmounts the dialog on close, so the next opening starts with its own values. Pass `validateOnInit` when the prefilled values may be invalid and errors should appear on open.

Read the generated command type before choosing field accessors; use its property names, not the labels shown in the dialog. Put required values already known to the caller in `initialValues`, not `onBeforeExecute` (validation runs first). For a `Date` property, choose `CalendarField` from `@cratis/components/CommandForm`; set `showTime` when the time is required. Put caller-owned post-save effects in `onSuccess`, not in a click or close handler.

## Avoid

- Don't execute a second command when the dialog closes.
- Don't put `CommandForm` inside `CommandDialog`; the dialog already contains the form. To generate fields inside an existing form or dialog, use `AutoCommandFields` from `@cratis/components/CommandForm`; it adds fields, not a second form.

## When it goes off the usual path

- **The server owns translated field messages:** send the selected locale through `<Arc httpHeadersCallback={() => ({ 'Accept-Language': locale })}>` and configure the backend to honor it. Return user-facing rule messages with the affected member names so the form can place them beside the fields. The header does not translate client-side errors or dialog labels.
- **Enter could activate confirmation on open:** use `cratis-components-accessibility` to choose the title or a safe action as the initial focus.
- **The command is refused:** keep the dialog open. A field violation needs a correction; denied authorization needs a caller with permission, not a different field value.

In the edit flow, type a new name, rerender the parent without closing the dialog, then submit. Verify that the command carries the typed name and the original ID.

## Related skills

- [Choose a control](../cratis-components-choose-control/SKILL.md) for a known field; [edit schema-defined data](../cratis-components-edit-schema-data/SKILL.md) when the fields are determined at runtime.

- [Confirm an action](../cratis-components-coordinate-feedback/SKILL.md)

For one submission across several steps, read [wizard.md](references/wizard.md).

For confirming a command without double close, read [confirmation.md](references/confirmation.md).
