---
name: cratis-components-coordinate-feedback
description: Use when confirming an action before executing it or showing a shared busy dialog while it runs. Not for forms that collect command fields (use cratis-components-submit-form).
compatibility: Requires react, @cratis/arc.react and @cratis/components.
---
<!-- cratis-ai-managed: skills/cratis-components-coordinate-feedback/SKILL.md -->

# Confirm before removing an author

1. Under the app's `Arc` and `CratisComponentsProvider`, register `ConfirmationDialog` once and mount the feature below that registration. Use the shared dialog for ordinary confirmation, such as removing an author from a list that can be restored.

```tsx
import { DialogComponents } from '@cratis/arc.react/dialogs';
import { ConfirmationDialog } from '@cratis/components/Dialogs';
import { RemoveAuthorButton } from './RemoveAuthorButton';

export const AuthorActions = ({ name, remove }: { name: string; remove: () => Promise<void> }) => (
    <DialogComponents confirmation={ConfirmationDialog}>
        <RemoveAuthorButton name={name} remove={remove} />
    </DialogComponents>
);
```

Put that registration at the app boundary when sharing it across features. If already registered, render just the button in the feature.

2. Open the confirmation on click and run the operation only on `DialogResult.Yes`. `remove` resolves only on success and rejects on failure. If it wraps an Arc command, check `isSuccess`; a returned result can still report refusal.

```tsx
import { useRef, useState } from 'react';
import { DialogButtons, DialogResult, useConfirmationDialog } from '@cratis/arc.react/dialogs';

export function RemoveAuthorButton({ name, remove }: { name: string; remove: () => Promise<void> }) {
    const [confirm] = useConfirmationDialog('Remove author?', `Remove ${name} from the library?`, DialogButtons.YesNo);
    const active = useRef(false);
    const [pending, setPending] = useState(false);
    const [failed, setFailed] = useState(false);
    async function onClick() {
        if (active.current) return;
        active.current = true;
        try {
            if (await confirm() !== DialogResult.Yes) return;
            setFailed(false);
            setPending(true);
            await remove();
        } catch { setFailed(true); }
        finally {
            active.current = false;
            setPending(false);
        }
    }
    return <><button type="button" disabled={pending} onClick={onClick}>Remove</button>
        {failed && <p role="alert">Could not remove {name}.</p>}</>;
}
```

## Show progress for the operation

Default to local pending feedback for a short row action. Keep the re-entry guard separate from visible progress: confirmation is a choice, not a request in flight. For a one-click row action without confirmation, use the same ref guard: set it before the first await and release it in `finally` on success or failure. Disabling the button on the next render is too late to guard a second invocation.

Choose this when the user must wait before continuing: add `busyIndicator={BusyIndicatorDialog}` to the registration and import `BusyIndicatorDialog` from `@cratis/components/Dialogs`. Import `{ useBusyIndicator }` from `@cratis/arc.react/dialogs` and add `const [showBusy, closeBusy] = useBusyIndicator('Removing author…');` in `RemoveAuthorButton`. After Yes, wrap `await remove()` with `void showBusy(); try { await remove(); } finally { closeBusy(); }`. Do not await `showBusy()`; it resolves when the dialog closes.

## Verify the outcome

- **No or dismissal:** do not call the removal operation.
- **Failure after Yes:** show the removal failure and allow retry. Confirmation is not evidence that removal succeeded.

## Choose this when confirmation is irreversible

The shared `ConfirmationDialog` uses the regular confirm-focus default. Use a custom `Dialog` opened with `useDialog`, or register a custom confirmation component that reads the request with `useDialogContext`, so you can set `initialFocus={DialogInitialFocus.Cancel}`. See `cratis-components-accessibility` for the focus check. Use [a command dialog](../cratis-components-submit-form/SKILL.md) if the confirmation also collects command fields.

For nonblocking notifications, mount one `Toaster` from `@cratis/components/Notifications`. Use `toast.info({ title: message })` for informational feedback. Treat `toastCommandResult` as common result presentation, not permission to retry or a policy for every refusal. Keep exception stacks out of user copy.
