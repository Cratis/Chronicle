<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript-commanddialog.md -->
# Command dialogs and steppers in TypeScript

## Contents

- Transform before executing
- Confirm before executing
- Submit from outside the dialog
- Yes and No buttons
- Several steps
- Read next



Everything here imports from `@cratis/components/CommandDialog` unless stated. Names are illustrative. The containers take every `CommandForm` prop plus their own; the catalog in the skill lists them.

## Transform before executing

`onBeforeExecute` receives the command instance after validation passes. Mutate it and return the same instance; it may be async. A spread copy loses the instance's `execute()` and accessors.

```tsx
<CommandDialog<ScheduleVisit> command={ScheduleVisit} title="Schedule visit"
    onBeforeExecute={visit => { visit.note = visit.note?.trim(); return visit; }}>
```

## Confirm before executing

`confirmBeforeExecute` receives the (transformed) values and executes only on `true`. Register `ConfirmationDialog` in `DialogComponents` above the component; call `useConfirmationDialog` in a child of that provider, not in the component that renders it.

```tsx
import { DialogButtons, DialogComponents, DialogResult, useConfirmationDialog } from '@cratis/arc.react/dialogs';
import { ConfirmationDialog } from '@cratis/components/Dialogs';

function ArchiveSiteDialog() {
    const [confirm] = useConfirmationDialog('Archive site?', 'Visitors lose access.', DialogButtons.YesNo);
    return (
        <CommandDialog<ArchiveSite> command={ArchiveSite} title="Archive site"
            confirmBeforeExecute={async () => (await confirm()) === DialogResult.Yes} />
    );
}

export const SiteDialogs = () => (
    <DialogComponents confirmation={ConfirmationDialog}>
        <ArchiveSiteDialog />
    </DialogComponents>
);
```

In an app that opens dialogs with `useDialog`, render the `useDialog` wrapper inside `DialogComponents`, usually registered once at the app root.

Any answer other than `true` skips execution without calling a result callback. A throw or rejection also skips it and is reported through `onException`, or logged when there is none.

## Submit from outside the dialog

On `CommandDialog` and `StepperCommandDialog`, `formRef.current?.execute()` runs the dialog's own submission, the one its confirm button runs: `onBeforeExecute`, `confirmBeforeExecute`, the command, the result callbacks, and the close on success. Do not close the dialog again afterwards.

The promise resolves with the command result when the command ran. When it did not run (a declined or failed confirmation, values changed while pending, a submission already running, or a close being decided) it resolves with a result whose `isSuccess` is `false` and that carries no errors. Always check `isSuccess`.

On a standalone `CommandStepper`, `formRef` reaches the inner `CommandForm`, so `execute()` skips the stepper's `onBeforeExecute` and `confirmBeforeExecute`. Use the stepper's Submit button instead.

## Yes and No buttons

Use `buttons={DialogButtons.YesNo}` when the dialog asks a question and has no fields to review; keep the default OK and Cancel for a form.

```tsx
<CommandDialog<ArchiveSite> command={ArchiveSite} title="Archive site?" initialValues={{ siteId }}
    buttons={DialogButtons.YesNo} />
```

- **Yes** runs the command exactly as OK does, including validation and `confirmBeforeExecute`.
- **No** and **Cancel** never run the command. `DialogButtons.YesNoCancel` adds Cancel; the close button and Escape count as Cancel.
- With `onCancel` set, No and Cancel both call it and cannot be told apart. To tell them apart, omit `onCancel` and read the result in `onClose`: `DialogResult.No` or `DialogResult.Cancelled`.
- After a successful Yes, `onConfirm` runs when set; otherwise `onClose` receives `DialogResult.Ok`.
- `yesLabel` and `noLabel` relabel the buttons. `StepperCommandDialog` has no `buttons` option.

## Several steps

Use `StepperCommandDialog` in a dialog and `CommandStepper` on a page. Give each step one `StepperPanel` with a distinct `header`; fields stay ordinary fields.

```tsx
<StepperCommandDialog<OnboardTenant> command={OnboardTenant} title="Onboard tenant" okLabel="Create">
    <StepperPanel header="Organization">
        <InputTextField<OnboardTenant> value={tenant => tenant.name} title="Name" />
    </StepperPanel>
    <StepperPanel header="Contact">
        <InputTextField<OnboardTenant> value={tenant => tenant.contactEmail} title="Email" type="email" />
    </StepperPanel>
</StepperCommandDialog>
```

`CommandStepper` takes the same children and no dialog props. It stays mounted after success, so leave the page from `onSuccess`:

```tsx
<CommandStepper<OnboardTenant, OnboardTenantResponse> command={OnboardTenant}
    onSuccess={response => navigate(`/tenants/${response.tenantId}`)}>
    {/* StepperPanel children */}
</CommandStepper>
```

A conditional step is `{needsBilling && <StepperPanel header="Billing">…</StepperPanel>}`; hiding it keeps its values and the command's rules for them.

Step rules:

- Each element child is one step; a fragment around several panels is one step.
- A step's fields are found in its panel's element tree; a field that a custom component renders internally does not count for that step.
- Next (or a header, with `linear` off) is refused while the current step shows field errors. These are displayed errors, not missing values: under blur validation an untouched blank field does not block it, unless `validateOnInit` is set.
- Moving back is always allowed. With `linear` (the default) headers are not clickable. `onChangeStep` reports an accepted move.
- `StepperCommandDialog` hides Submit until the last step and a valid form, and offers no footer Cancel unless `showCancel` is set.
- `CommandStepper` shows Submit on the last step, disabled while the form is invalid or busy, or while any step shows field errors. While `onBeforeExecute`, confirmation or the command is pending, Next and Submit are disabled and Submit shows a spinner; Previous stays enabled. `isBusy` is for work the page owns: it disables Previous, Next and Submit and sets `data-busy` on the stepper parts. It does not disable step headers (clickable with `linear={false}`) or the fields, and shows no spinner. To lock the fields during host work, disable them yourself, for example with a `<fieldset disabled>` around the fields inside each panel. On `CommandStepper`, `showNavigation={false}` hides the whole built-in footer, Submit included, and `showSubmit={false}` hides only Submit; labels fall back to the provider's stepper messages.
- `CommandStepper` has no Cancel button and no `onCancel`. Default: put a cancel or back action on the surrounding page and navigate away or remove the wizard. Choose `StepperCommandDialog` only when the task needs dismissal in place. Leaving the page does not abort a command that has already started. Avoid reloading the page to clear the wizard, and turning an inline wizard into a dialog only to get Cancel.

## Read next

- [`typescript-commanddialog-layout.md`](typescript-commanddialog-layout.md) — read when styling the stepper, controlling visibility or setting the dialog layout, footer and announcements.
