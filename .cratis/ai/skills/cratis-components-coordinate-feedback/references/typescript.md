<!-- cratis-ai-managed: skills/cratis-components-coordinate-feedback/references/typescript.md -->
# Coordinate dialogs and feedback in TypeScript

## Contents

- Entry points
- Mount the hosts and styles
- Confirm, execute and report
- Block while long work runs
- Overlapping busy work
- Topic references
- Common mistakes

Cratis Components and the Arc dialog hooks are React-only, so this reference applies whatever SDK the backend uses. Names such as `ArchiveProject`, `ExportProjects` and `Projects` are illustrative.

## Entry points

| Import from | What |
| --- | --- |
| `@cratis/arc.react` | `Arc` |
| `@cratis/arc.react/dialogs` | `DialogComponents`, `useConfirmationDialog`, `useBusyIndicator`, `useDialog`, `useDialogContext`, `useDialogSliceLocation`, `DialogButtons`, `DialogResult` |
| `@cratis/arc/commands` | `ICommandResult` |
| `@cratis/components` | `CratisComponentsProvider` |
| `@cratis/components/Dialogs` | `Dialog`, `ConfirmationDialog`, `BusyIndicatorDialog`, `DialogInitialFocus` |
| `@cratis/components/Notifications` | `toast`, `toastCommandResult`, `Toaster`, `setToastDispatch` |

## Mount the hosts and styles

Nest the hosts once at the application root. `toaster` mounts the one toaster; `DialogComponents` sits inside the provider so the shared dialogs get its labels and icons. Its children must be elements.

```tsx
import { Arc } from '@cratis/arc.react';
import { DialogComponents } from '@cratis/arc.react/dialogs';
import { CratisComponentsProvider } from '@cratis/components';
import { BusyIndicatorDialog, ConfirmationDialog } from '@cratis/components/Dialogs';
import { Projects } from './Projects';

export const App = () => (
    <Arc>
        <CratisComponentsProvider toaster>
            <DialogComponents confirmation={ConfirmationDialog} busyIndicator={BusyIndicatorDialog}>
                <Projects />
            </DialogComponents>
        </CratisComponentsProvider>
    </Arc>
);
```

Pass `toaster={{ position: 'bottom-right' }}` to configure it. Mount `<Toaster />` yourself only when the provider's `toaster` is off.

Load the stylesheets once, from a CSS file the application entry imports:

```css
@import '@cratis/components/tokens';
@import '@cratis/components/styles';
@import '@cratis/components/theme'; /* optional baseline look */
```

To load only the surfaces you mount, replace `styles` with `@cratis/components/styles/base` followed by `@cratis/components/Dialogs/styles` and `@cratis/components/Notifications/styles` (plus the sheets of the other surfaces you use). Never load the aggregate and the area sheets together. Without the dialog sheet, dialogs render unstyled; without the notifications sheet, toasts do.

## Confirm, execute and report

Confirm first, execute the generated command only on `Yes`, and report every outcome. `toastCommandResult` leaves two gaps, so close them:

- `execute` resolves with a failed result for server and network errors, but rejects when building the request throws, for example in a validator or a headers callback. Nothing reached the server; catch it and show an error.
- A failed result that is authorized, valid and without exceptions shows no toast. Show your own error.

Do not word a failure as "try again". Only when `result.isRetryable` is true may the same command succeed later; offer a retry, for example as the toast's `action`, only then. Guard re-entry with a ref set before the first `await`: a disabled button only takes effect on the next render.

```tsx
import { useRef, useState } from 'react';
import type { ICommandResult } from '@cratis/arc/commands';
import { DialogButtons, DialogResult, useConfirmationDialog } from '@cratis/arc.react/dialogs';
import { toast, toastCommandResult } from '@cratis/components/Notifications';
import { ArchiveProject } from './ArchiveProject';

/** toastCommandResult plus an error for the failures it leaves silent. */
export const reportResult = <T,>(result: ICommandResult<T>, successTitle: string, failureTitle: string) => {
    if (toastCommandResult(result, { successTitle })) return true;
    if (result.isAuthorized && result.isValid && !result.hasExceptions) toast.error({ title: failureTitle });
    return false;
};

export const ArchiveProjectButton = ({ projectId, name }: { projectId: string; name: string }) => {
    const [command] = ArchiveProject.use();
    const [confirm] = useConfirmationDialog('Archive project?', `Archive ${name}?`, DialogButtons.YesNo);
    const active = useRef(false);
    const [pending, setPending] = useState(false);

    const archive = async () => {
        if (active.current) return;
        active.current = true;
        try {
            if (await confirm() !== DialogResult.Yes) return;
            setPending(true);
            command.projectId = projectId;
            reportResult(await command.execute(), `${name} archived`, `Could not archive ${name}`);
        } catch {
            toast.error({ title: `Could not archive ${name}` });
        } finally {
            active.current = false;
            setPending(false);
        }
    };

    return <button type='button' disabled={pending} onClick={archive}>Archive</button>;
};
```

Use the boolean `reportResult` returns to gate follow-up work, such as closing a pane. For a validation error that belongs to a field, show it next to the field as well; the toast is not enough.

## Block while long work runs

Use the busy indicator only when the user must not continue until the work finishes. Do not await `showBusy()`; it settles only when the indicator closes. Close it in `finally`, because the indicator has no button.

```tsx
const [exportCommand] = ExportProjects.use();
const [showBusy, closeBusy] = useBusyIndicator('Exporting projects', 'This can take a minute.');

const exportAll = async () => {
    void showBusy();
    try {
        reportResult(await exportCommand.execute(), 'Export ready', 'Export failed');
    } catch {
        toast.error({ title: 'Export failed' });
    } finally {
        closeBusy();
    }
};
```

## Overlapping busy work

The application has one busy indicator, and any `closeBusy()` hides it. When independent work can block at the same time, route all of it through one owner that counts running work and closes only at zero. Render the owner inside `DialogComponents`.

```tsx
import { createContext, useContext, useRef, type ReactNode } from 'react';
import { useBusyIndicator } from '@cratis/arc.react/dialogs';

type RunBlocking = <T>(work: () => Promise<T>) => Promise<T>;
const BlockingWork = createContext<RunBlocking>((work) => work());

export const BlockingWorkProvider = ({ children }: { children: ReactNode }) => {
    const [showBusy, closeBusy] = useBusyIndicator('Working', 'Please wait.');
    const running = useRef(0);
    const run: RunBlocking = async (work) => {
        if (running.current++ === 0) void showBusy();
        try {
            return await work();
        } finally {
            if (--running.current === 0) closeBusy();
        }
    };
    return <BlockingWork.Provider value={run}>{children}</BlockingWork.Provider>;
};

export const useBlockingWork = () => useContext(BlockingWork);
```

Callers then wrap their work, for example `await runBlocking(() => exportCommand.execute())`, and never call `useBusyIndicator` themselves. For prompts that independent code can raise at the same time, give each its own `useDialog` dialog instead of the shared confirmation.

## Topic references

- [Dialog prop mapping](dialog-props.md): migrate a PrimeReact dialog’s width, buttons and close handlers.
- [Custom dialogs](typescript-dialogs.md): dialogs that return a value, async confirm with `isBusy` and `refusalFeedback`, side sheets, irreversible confirmation, app-wide header actions and labels.
- [Notifications](typescript-notifications.md): toast calls, updating and promise tracking, `toastCommandResult` options, the toaster and routing toasts in tests.

## Common mistakes

- Confusing body layout with frame size: use the frame’s `width` for sizing; see [Dialog props](dialog-props.md).
- Leaving a busy indicator open after a rejected operation: close it in `finally`.
