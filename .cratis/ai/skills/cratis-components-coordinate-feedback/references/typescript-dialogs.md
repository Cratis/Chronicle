<!-- cratis-ai-managed: skills/cratis-components-coordinate-feedback/references/typescript-dialogs.md -->
# Custom dialogs in TypeScript

## Contents

- Return a value
- Refuse a confirm after async work
- Irreversible confirmation
- Side sheet without useDialog
- App-wide header actions and labels

Names such as `ExportOptionsDialog` and `HelpLink` are illustrative. `Dialog` and `DialogInitialFocus` come from `@cratis/components/Dialogs`; the hooks, `DialogButtons` and `DialogResult` from `@cratis/arc.react/dialogs`; `CratisComponentsProvider` from `@cratis/components`.

## Return a value

The dialog declares its input as props and closes through `useDialogContext`. The caller gives `useDialog` the response type and the input type, renders the wrapper once and decides what to do with the answer. Content unmounts on close, so `useState` seeded from the input starts fresh on every opening.

```tsx
import { useState } from 'react';
import { DialogResult, useDialog, useDialogContext } from '@cratis/arc.react/dialogs';
import { Dialog } from '@cratis/components/Dialogs';

type ExportInput = { suggestedName: string };
type ExportOptions = { fileName: string; includeArchived: boolean };

const ExportOptionsDialog = ({ suggestedName }: ExportInput) => {
    const { closeDialog } = useDialogContext<ExportInput, ExportOptions>();
    const [fileName, setFileName] = useState(suggestedName);
    const [includeArchived, setIncludeArchived] = useState(false);

    return (
        <Dialog
            title='Export projects'
            okLabel='Export'
            isValid={fileName.trim().length > 0}
            onConfirm={() => {
                closeDialog(DialogResult.Ok, { fileName: fileName.trim(), includeArchived });
                return true;
            }}>
            <label>File name <input value={fileName} onChange={(e) => setFileName(e.target.value)} /></label>
            <label><input type='checkbox' checked={includeArchived} onChange={(e) => setIncludeArchived(e.target.checked)} /> Include archived</label>
        </Dialog>
    );
};

export const ExportButton = ({ download }: { download: (options: ExportOptions) => void }) => {
    const [ExportOptionsWrapper, showExportOptions] = useDialog<ExportOptions, ExportInput>(ExportOptionsDialog);

    const open = async () => {
        const [result, options] = await showExportOptions({ suggestedName: 'projects.csv' });
        if (result === DialogResult.Ok && options) download(options);
    };

    return <>
        <button type='button' onClick={open}>Export</button>
        <ExportOptionsWrapper />
    </>;
};
```

`onConfirm` returns `true` after closing; any other return counts as a refused confirm. Cancel, the X, Escape and a backdrop click resolve `[DialogResult.Cancelled]` with no handler. If the dialog only collects command fields and executes the command, use `CommandDialog` instead (see `cratis-components-submit-form`).

## Refuse a confirm after async work

Set `isBusy` while `onConfirm` runs, and return `false` to keep the dialog open. Return a boolean on every path, `true` after closing yourself, and catch failures: a rejected callback leaves the dialog open without any refusal feedback. `fileExists` stands in for your own check. On `false` the dialog announces the refusal and moves focus; `refusalFeedback` replaces the message or the focus target.

```tsx
const [busy, setBusy] = useState(false);
const input = useRef<HTMLInputElement>(null);

<Dialog
    title='Export projects'
    isBusy={busy}
    onConfirm={async () => {
        setBusy(true);
        try {
            if (await fileExists(fileName)) return false;
            closeDialog(DialogResult.Ok, { fileName, includeArchived });
            return true;
        } catch {
            return false;
        } finally {
            setBusy(false);
        }
    }}
    refusalFeedback={() => ({ message: 'That file name cannot be used. Choose another name.', focus: input.current })}>
    <input ref={input} value={fileName} onChange={(e) => setFileName(e.target.value)} />
</Dialog>
```

`isBusy` does not reach the header. Disable your own `headerActions` from the same state, and set `hideGlobalHeaderActions={busy}` when an app-wide action could interfere with the pending work.

## Irreversible confirmation

The shared `ConfirmationDialog` focuses the confirm button. For a permanent action, give that prompt its own dialog with focus on the safe choice. With `YesNo`, `DialogInitialFocus.Cancel` focuses No.

```tsx
const DeleteProjectDialog = ({ name }: { name: string }) => (
    <Dialog title='Delete project?' buttons={DialogButtons.YesNo} yesLabel='Delete' initialFocus={DialogInitialFocus.Cancel}>
        <p>{name} and its history are deleted permanently.</p>
    </Dialog>
);

// In the caller; render <DeleteProjectWrapper /> once.
const [DeleteProjectWrapper, showDeleteProject] = useDialog(DeleteProjectDialog);

const remove = async () => {
    const [result] = await showDeleteProject({ name });
    if (result === DialogResult.Yes) { /* execute the command */ }
};
```

Registering a different `confirmation` on `DialogComponents` changes every confirmation in the application; do that only when all of them should focus Cancel.

## Side sheet without useDialog

A `Dialog` rendered directly controls `visible` itself. `placement='end'` draws a full-height sheet on the inline end edge.

```tsx
const [open, setOpen] = useState(false);

<Dialog title='Project details' placement='end' visible={open} buttons={DialogButtons.Ok} okLabel='Close' onClose={() => setOpen(false)}>
    <ProjectSummary />
</Dialog>
```

Do not nest such a `Dialog` inside a `useDialog` dialog: it would close the outer dialog. Give the nested dialog its own `useDialog`.

## App-wide header actions and labels

```tsx
<CratisComponentsProvider
    toaster
    dialogHeaderActions={(dialog) => dialog.isCommandDialog ? null : <HelpLink topic={dialog.title} />}
    value={{ messages: { dialog: { yes: 'Ja', no: 'Nei', ok: 'OK', cancel: 'Avbryt' } } }}>
    {children}
</CratisComponentsProvider>
```

The renderer runs as a component for every dialog, so it may call hooks. Inside a tracked dialog, `useDialogSliceLocation()` returns the module, feature and slice the dialog was opened from. Pass `{ slice, title, trackInApplicationContext: false }` options to `useDialog` to set an explicit location, name the dialog, or keep it out of the application context.
