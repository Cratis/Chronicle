<!-- cratis-ai-managed: skills/cratis-components-coordinate-feedback/references/typescript-notifications.md -->
# Notifications in TypeScript

Import from `@cratis/components/Notifications`. Names such as `ArchiveProject` and `saveLayout` are illustrative.

## Show, update and track

```ts
import { toast } from '@cratis/components/Notifications';

const id = toast.info({ title: 'Waiting for approval', loading: true });
toast.update(id, { title: 'Approved', severity: 'success', loading: false });

toast.warn({
    title: 'Layout not saved',
    description: 'Your changes are kept on this device.',
    action: { children: 'Retry', onClick: () => void saveLayout() },
});

await toast.promise(saveLayout(), {
    loading: { title: 'Saving layout…' },
    success: { title: 'Layout saved', severity: 'success' },
    error: { title: 'Could not save layout', severity: 'error' },
});
```

A loading toast stays until updated; each update restarts the timeout. `toast.dismiss(id)` removes one toast and `toast.dismiss()` removes all. `toast.promise` only knows whether the promise resolved. A command's `execute` resolves even when the command is refused, so report command results with `toastCommandResult` instead.

## Report a command result

```ts
const [command] = ArchiveProject.use();
command.projectId = projectId;
const archived = toastCommandResult(await command.execute(), {
    successTitle: 'Project archived',
    validationTitle: 'Could not archive project',
    validationDescription: (results) => results.map((r) => r.message).join(' '),
});
if (archived) closePane();
```

Pass every title in a localized application; the defaults are English. Set `showSuccess: false` when the screen already shows the change. A `false` return does not mean a toast was shown, and `execute` can reject: add both fallbacks from Confirm, execute and report in the main TypeScript reference.

## Toaster

With `toaster` on `CratisComponentsProvider` you need nothing else: it shows the newest 3 toasts at the top right and dismisses each after 6 seconds. To configure it, pass an object: `toaster={{ position: 'bottom-center', limit: 5, timeout: 8000 }}`; a timeout below 5 seconds is raised to 5. Mount `<Toaster />` yourself only when the provider's toaster is off, and only once. The close button's name comes from `pt.close`'s `aria-label`, else `dismissAriaLabel`, else `messages.notifications.dismiss`, else "Dismiss". The region's comes from `regionAriaLabel`, else `messages.notifications.region`, else "Notifications"; an `aria-label` in `pt.region` is overridden.

## Route toasts in tests

`setToastDispatch` sends every `toast` and `toastCommandResult` call to your own `ToastDispatch` and returns a function that restores the previous dispatch. Use it to assert what the user would see without rendering a toaster.

```ts
import { setToastDispatch, type ToastOptions, type ToastSeverity } from '@cratis/components/Notifications';

const shown: ToastOptions[] = [];
const record = (severity: ToastSeverity) => (options: ToastOptions) => { shown.push({ ...options, severity }); return 'id'; };
const restore = setToastDispatch({
    show: (options) => { shown.push(options); return 'id'; },
    update: (id) => id,
    dismiss: () => {},
    promise: (work) => work,
    success: record('success'), info: record('info'), warn: record('warn'),
    error: record('error'), secondary: record('secondary'), contrast: record('contrast'),
});
// act, then assert on `shown`
restore();
```
