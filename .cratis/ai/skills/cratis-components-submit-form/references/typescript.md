<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript.md -->
# Collect and submit a generated command in TypeScript

## Contents

- Imports
- Default path: a command dialog
- Return the response to the caller
- Edit a selected item
- Topic references
- Avoid
- When it goes off the usual path

Cratis Components and Arc React are React libraries, so this is the binding whatever SDK the backend uses. Command, query, component and property names below are illustrative; use the proxies the app generates from its backend. Submitting requests the change; success does not prove an event committed or a read model updated.

## Imports

| What | Import from |
| --- | --- |
| `CommandDialog`, `CommandStepper`, `StepperCommandDialog`, `StepperPanel`, `applyBeforeExecute`, callback types | `@cratis/components/CommandDialog` |
| `CommandStepper` alone (same component), for a page that loads only the `CommandStepper` area stylesheet | `@cratis/components/CommandStepper` |
| Fields, `AutoCommandForm`, `AutoCommandFields`, field-type registry, field markers | `@cratis/components/CommandForm` |
| `CommandForm`, `CommandFormDefaults`, `ValidationMessage`, `ValidationSummary`, `asCommandFormField`, `withCommandFormFieldBinding`, form hooks | `@cratis/arc.react/commands` |
| `useDialog`, `useDialogContext`, `DialogResult`, `DialogButtons`, `DialogComponents`, `useConfirmationDialog` | `@cratis/arc.react/dialogs` |
| `ConfirmationDialog` | `@cratis/components/Dialogs` |
| `Guid` | `@cratis/fundamentals` |

Arc React's commands entry also exports plain `InputTextField`, `NumberField`, `CheckboxField`, `RadioButtonField`, `RadioGroupField`, `TextAreaField`, `SelectField` and `RangeField`. In a Components application import every field from `@cratis/components/CommandForm`. Pass the command type as the generic on containers and fields (`<CommandDialog<RegisterOperator>>`, `<InputTextField<RegisterOperator>>`) so accessors are checked; add the response type as the second container generic when you read the response.

## Default path: a command dialog

The app renders `<Arc>` around `CratisComponentsProvider`. Seed values the person does not type, such as a new identifier, in `initialValues`, captured once per opening:

```tsx
import { useState } from 'react';
import { CommandDialog } from '@cratis/components/CommandDialog';
import { InputTextField } from '@cratis/components/CommandForm';
import { Guid } from '@cratis/fundamentals';
import { RegisterOperator } from './RegisterOperator';

export function AddOperator() {
    const [initialValues] = useState(() => ({ id: Guid.create() }));
    return (
        <CommandDialog<RegisterOperator> command={RegisterOperator} title="Add operator"
            okLabel="Add" initialValues={initialValues}>
            <InputTextField<RegisterOperator> value={operator => operator.name} title="Name" />
        </CommandDialog>
    );
}
```

Open it from the owning screen. Render the wrapper `useDialog` returns once, beside the button; it supplies the dialog context that closes the dialog:

```tsx
import { useDialog } from '@cratis/arc.react/dialogs';
import { AddOperator } from './AddOperator';

export function AddOperatorButton() {
    const [AddOperatorDialog, showAddOperator] = useDialog(AddOperator);
    return (
        <>
            <button type="button" onClick={() => void showAddOperator()}>Add operator</button>
            <AddOperatorDialog />
        </>
    );
}
```

Add no submit handler: OK runs the command, success closes, failure keeps the dialog open with field errors and the summary.

## Return the response to the caller

When the caller needs the command's response, take `closeDialog` from `useDialogContext<object, TResponse>()` (input type first, result type second) and close with it from `onSuccess`; the automatic close passes no value. The caller awaits `[result, response]` from the show function:

```tsx
const { closeDialog } = useDialogContext<object, RegisterOperatorResponse>();
// …
<CommandDialog<RegisterOperator, RegisterOperatorResponse> command={RegisterOperator} title="Add operator"
    onSuccess={response => closeDialog(DialogResult.Ok, response)}>
```

```tsx
const [AddOperatorDialog, showAddOperator] = useDialog<RegisterOperatorResponse>(AddOperator);
const [result, response] = await showAddOperator();
if (result === DialogResult.Ok && response) { /* use response */ }
```

The awaited result is the button that closed the dialog: `DialogResult.Ok` with the default footer, `DialogResult.Yes` after a successful run from a `DialogButtons.YesNo` or `YesNoCancel` footer, `DialogResult.No` or `DialogResult.Cancelled` when dismissed. The dialog's own `onClose` gate receives `DialogResult.Ok` after any successful run, whichever button started it; test the awaited result, not the gate's argument, in the opener.

## Edit a selected item

Pass the selection as dialog input: `useDialog<TResponse, TInput>(EditOperator)` and `showEditOperator({ id, name })`. The dialog component receives that input as props; capture it once with `useState(() => ({ id, name }))` and pass it as `initialValues`. `useDialog` unmounts the dialog on close, so each opening starts from its own snapshot. Add `validateOnInit` when prefilled values may already be invalid. To load the current state instead of passing it, use `populateFromQuery={OperatorById}` with `populateFromQueryArgs={{ id }}` on a single-item query.

## Topic references

- [Fields](typescript-fields.md): every field with an example, nested data, custom fields and generated forms (nested data, custom fields and generated forms are in [Nested data, custom fields and generated forms](typescript-fields-custom.md)).
- [Command dialogs and steppers](typescript-commanddialog.md): transforms, confirmation, submitting through `formRef`, step rules, steppers and their parts, controlled visibility and the dialog footer (stepper styling, controlled visibility and the footer are in [Stepper layout and dialog presentation](typescript-commanddialog-layout.md)).
- [Inline CommandForm](typescript-commandform.md): the inline form, `formRef.execute()` and its result contract, form context operations, computed displays, dependent dropdowns, autosave, validation freshness, display customization and shared defaults (extending, autosave, validation state and shared defaults are in [Extend and customize an inline CommandForm](typescript-commandform-extend.md)).

## Avoid

- Putting `CommandForm` inside a container; the container already is the form. To generate fields inside one, use `AutoCommandFields`.
- Executing a second command from a close or click handler; put caller-owned effects in `onSuccess`.
- Calling `formRef.current?.execute()` on a standalone `CommandStepper`; it reaches the inner form and skips the stepper's transform and `confirmBeforeExecute`. Use the stepper's Submit. (On `CommandDialog` and `StepperCommandDialog` it runs the dialog's own submission.)
- Required values known to the caller in `onBeforeExecute`; a dialog or stepper keeps Submit disabled while the form is invalid, and that gate is evaluated before the transform runs (the command's own validation at execution runs after it), so they belong in `initialValues`.
- Returning a spread copy (`{ ...command }`) from `onBeforeExecute`; mutate and return the instance you receive.
- Constructing the `initialValues` object inline when it holds a fresh `Guid.create()`; capture it once with `useState`.
- Calling the generated command's `use()` (or `useCommand`) for the command a form already edits; that is a second instance and it can submit different values from those on screen. Read and submit through the form: see [Extend and customize an inline CommandForm](typescript-commandform-extend.md), "Extend the form".
- Passing a command instance, or a spread of one, as `initialValues`; spreading a generated command does not copy its properties. Pass a plain object of values.

## When it goes off the usual path

- **UI language and translated validation text:** see `cratis-arc-react-bind-slice`, `references/typescript-localization.md`. Do not send `Accept-Language` yourself.
- **Initial focus or Enter safety:** see `cratis-components-accessibility` (where installed).
- **Choosing a control or runtime-defined fields:** see `cratis-components-choose-control` (where installed) and `cratis-components-edit-schema-data` (where installed).
- **Shared confirmation and busy dialogs:** see `cratis-components-coordinate-feedback` (where installed).
