---
name: cratis-components-coordinate-feedback
description: Use when an action needs a confirmation, a blocking busy indicator, a custom dialog that returns a typed value, or a toast reporting an outcome. Not for a dialog that collects and executes command fields (use cratis-components-submit-form).
compatibility: Requires react, @cratis/arc.react and @cratis/components.
---
<!-- cratis-ai-managed: skills/cratis-components-coordinate-feedback/SKILL.md -->

# Coordinate dialogs and feedback

## Contents

- How it works
- Choose the feedback
- Default path
- Runtime behavior
- Capability catalog
- Verify

A caller asks, awaits an answer and decides; a dialog only reports the user's choice. Arc owns the dialog lifecycle: opening, the pending promise, the result and the slice scope. Components owns the presentation: the dialog frame, the built-in confirmation and busy views, and the toast region.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Cratis Components and Arc's dialog hooks are React-only, so their imports and examples are in the typescript reference whatever SDK the backend uses; no backend SDK takes part. Names in examples are illustrative.

## How it works

- **Shared host dialogs.** The application registers one confirmation component and one busy-indicator component at the root with `DialogComponents`. Any descendant raises them through `useConfirmationDialog` or `useBusyIndicator`. Each raise renders the registered component with a request (title, message and, for a confirmation, the button set) and resolves when it closes. Each exists once for the whole application.
- **Custom dialogs.** `useDialog` binds a dialog component to the calling component and returns a wrapper to render, a show function and the dialog context. Show renders the wrapper's content and returns a promise. The dialog calls `closeDialog` with a result and an optional value, which hides it and resolves the promise with that result-and-value pair.
- **The frame.** Components `Dialog` draws the modal or side sheet. When rendered inside a `useDialog` dialog, its predefined buttons and dismissal paths call `closeDialog` for you, subject to its callbacks.
- **Scope.** Dialog content runs in a child slice scope of the component that opened it. Commands and queries inside the dialog therefore resolve as if they were on the opener's page. Unless opted out, the open dialog is tracked in the Arc application context.
- **Toasts.** `toast` writes to one app-wide queue. It needs no hook, so any code can call it. One mounted toaster renders the queue.

## Choose the feedback

| Need | Use |
| --- | --- |
| A yes/no or ok/cancel decision before an action | The shared confirmation, raised with `useConfirmationDialog` |
| The user cannot continue until long work finishes | The shared busy indicator, raised with `useBusyIndicator` |
| Your own content that returns a typed value to the caller | `Dialog` with `useDialog` and `useDialogContext` |
| A detail pane against the side of the viewport | `Dialog` with `placement` `start` or `end` |
| Fields that bind to a command and execute it on OK | `CommandDialog`: see `cratis-components-submit-form` |
| A transient outcome that needs no answer | `toast` |
| The outcome of a command executed outside a dialog | `toastCommandResult` |
| Any of the dialogs above, raised from a view model | `IDialogs`: see `cratis-arc-react-separate-view-model` |

- For a quick command behind a button, disable the button while the command is in flight instead of a busy modal, which would only flash.
- Keep a recoverable field error next to its field. A toast must not be the only place where the user learns why submitting failed.
- Do not use `window.confirm`, a vendor modal or a hand-built Yes/No dialog. Each one bypasses the shared look, the focus handling and the slice scope. A renderer adapter changes how `Dialog` is drawn, not this API (see `cratis-components-theme-application`).

## Default path

1. **Mount the hosts and styles once.** At the application root, nest `Arc`, then `CratisComponentsProvider` with `toaster` enabled, then `DialogComponents` around the application, with `confirmation` set to Components `ConfirmationDialog` and `busyIndicator` to `BusyIndicatorDialog`. `DialogComponents` renders the registered dialogs inside itself, so the providers above supply labels and scope. Register both: without `confirmation`, every confirmation stays pending forever. Load the Components stylesheets once from the root CSS: `tokens`, then `styles` (or `styles/base` plus `Dialogs/styles` and `Notifications/styles`), then the optional `theme`. Done when a styled confirmation appears; one that resolves `Cancelled` at once without appearing has no `DialogComponents` above it.
2. **Confirm before acting.** Take show from `useConfirmationDialog`. Pass a title, a message and the `YesNo` buttons, to the hook as defaults or to each call. Await the call and proceed only on `Yes` (`Ok` for `OkCancel`): the X, Escape and a backdrop click report `Cancelled`, not `No`. Guard the trigger against re-entry. Done when Yes archives the project, and No, Escape and the X each leave it untouched.
3. **Block while long work runs.** Take show and close from `useBusyIndicator` with a title and message. Call show **without awaiting it**, because its promise settles only when the indicator closes. Run the work and close in a `finally`. The busy dialog has no buttons and cannot be dismissed, so a missed close leaves the user stuck. When independent work can overlap, use one app-wide owner (see Shared hosts below). Done when the indicator disappears both after success and after a thrown error.
4. **Return a value from your own dialog.** In the caller, `useDialog` takes the dialog component, with the response type first and the input type second. Render the returned wrapper once. Await show with the input, then check both the result and the value before using it. The dialog receives the input as props; `useDialogContext`, with the request type first and the response type second, gives the same `request` and `closeDialog`. Render `Dialog` with a `title`, keep confirm disabled through `isValid` until the input is complete, and in `onConfirm` close with `Ok` and the value, then return `true`. With the default OK/Cancel footer, Cancel, the X, Escape and a backdrop click need no handler: they resolve `Cancelled` without a value. Done when OK hands the value to the caller and every cancel path hands back none.
5. **Report the outcome.** After executing a command outside a dialog, pass its result to `toastCommandResult` with a success title, and gate follow-up work, such as a refresh, on the returned boolean. Close its two gaps: execution rejects when building the request throws (nothing was sent; catch it and show an error toast), and a failed result that is authorized, valid and without exceptions shows no toast (show your own error). Do not suggest trying again unless the result reports `isRetryable`. For other outcomes, call `toast` with the `success`, `info`, `warn` or `error` severity and a `title` and `description`. Done when success, refusal, invalid input, a server error and a rejection each show a toast. If nothing appears, no toaster is mounted.

## Runtime behavior

- **One pending answer per `useDialog`.** Showing again before the dialog closes replaces the pending answer, so the first caller's promise never settles. Await the answer, or disable the trigger, before reopening. On close the content unmounts, so its local state starts fresh on the next opening. Inside a `useDialog` dialog, leave `Dialog`'s `visible` at its default.
- **Shared hosts are single instances.** The same rule holds app-wide for the shared confirmation and busy indicator. A confirmation raised while another is open replaces its request, and the first caller never gets an answer. Any caller's close hides the busy indicator, even while another caller's work still runs. When independent callers can overlap, coordinate app-wide: route blocking work through one owner that counts running work and closes at zero (see Overlapping busy work in your language reference), and give a prompt that can coincide with another its own `useDialog` dialog.
- **How `Dialog` closes.** For Ok and Yes: with `onConfirm` set, the dialog closes only if `onConfirm` returns `true`. With only `onClose` set, it closes unless `onClose` returns `false`. With neither, it closes with the button's result. Cancel, No, the X, Escape and a backdrop click follow the same rules with `onCancel`. Callbacks may be async, and the dialog awaits them; a rejected callback leaves the dialog open with no feedback, so catch and return `false`. Automatic closing never carries a value; call `closeDialog` yourself to return one, then return `true`, since any other return counts as a refused confirm.
- **Refused confirmation.** When a confirm does not close the dialog, focus returns to the confirm button, or to the title when confirm is disabled. A polite announcement tells the user that the action was not completed. Use `refusalFeedback` to replace that message or the focus target for one refusal.
- **Dismissal.** A predefined `DialogButtons` set enables the X, Escape and backdrop dismissal. A custom footer, or no footer, disables all three. `dismissable` sets the combined default, and `showCloseButton`, `closeOnEscape` and `dismissOnOutsideClick` each override it. With a custom footer, wire its handlers and always leave the user a way out.
- **Busy state.** `isBusy` disables the footer, the close button, Escape and backdrop dismissal, and makes the content inert; confirm stays focusable but ignores activation. Header actions, yours and the app-wide ones, stay active: disable your own from the same state, and hide app-wide ones with `hideGlobalHeaderActions` when they could interfere. Set `isBusy` while your own confirm work is pending; an async callback does not set it.
- **Initial focus.** The confirm button gets focus by default, which arms it: one more Enter confirms. For an irreversible choice, focus `Cancel`. For a dialog that must be read first, or one without a confirm button, focus `Content`; `Confirm` with no confirm button focuses nothing. The shared `ConfirmationDialog` keeps the default; for irreversible prompts see Irreversible confirmation in your language reference.
- **Outside `useDialog`.** A `Dialog` rendered directly has no context to close through. Its callbacks must update `visible` themselves. Nested inside another `useDialog` dialog, it closes that outer dialog instead, so give a nested dialog its own `useDialog`.
- **Missing host.** Without `DialogComponents` above the caller, confirmation and busy show calls resolve to `Cancelled` at once, and close does nothing. Closing the busy indicator resolves its show call with `Cancelled`.
- **Application context.** Tracked dialogs appear in the application context's dialog stack, with the bottom one first. The focused location follows the top-most dialog. The built-in confirmation and busy dialogs are untracked. `useDialogSliceLocation` returns the empty location outside a tracked dialog.
- **Toast queue.** The queue is shared by the whole application. Nothing renders without a mounted toaster, and two toasters show every toast twice. The toaster shows the newest `limit` toasts. Error toasts are alerts, other toasts are status messages, and the region is a polite live region. Auto-dismiss uses the toast's `duration` or the toaster's `timeout`, at least five seconds, and pauses while a toast is hovered or focused. Toasts with `duration` 0, and loading toasts, stay until dismissed or updated.

## Capability catalog

### Shared host dialogs

| API | What and when |
| --- | --- |
| `DialogComponents` | Root registration. `confirmation` and `busyIndicator` take the components rendered for each request; `children`, one or more elements, is the application. Mount it once, above every caller. |
| `ConfirmationDialog` | Components' confirmation view. It shows the request's title, message and buttons, with confirm focused. |
| `BusyIndicatorDialog` | Components' busy view. It shows the title, the message and a labeled spinner, with no buttons, and cannot be dismissed. |
| `useConfirmationDialog` | Optional default title, message and buttons. Returns a one-item array holding show. Show takes the same three optional values, which override the defaults. Without buttons it shows Ok alone. Resolves to a `DialogResult`, not a pair. |
| `useBusyIndicator` | Optional default title and message. Returns show and close. Show takes optional overrides and resolves when the indicator closes. |
| `ConfirmationDialogRequest`, `BusyIndicatorDialogRequest` | The request a custom confirmation or busy component receives, both as props and as the context `request`. |
| `DialogComponentsContext`, `IDialogComponents` | The registered components with their show and close functions, for infrastructure built on the host. |
| `ShowConfirmationDialog`, `ShowBusyIndicatorDialog`, `CloseBusyIndicatorDialog` | The types of the functions the two hooks return. |

### Custom dialog lifecycle

| API | What and when |
| --- | --- |
| `useDialog` | Takes the component and optional options. Returns the wrapper, show and the context. Extra props on the wrapper are overridden by the shown input. The context's `closeDialog` closes the dialog from the caller side. |
| Option `slice` | An explicit module, feature and slice for the dialog's scope. Parts not given are empty. It wins over the inherited location. |
| Option `title` | The title reported in the application context. |
| Option `trackInApplicationContext` | Set to false to keep the dialog out of the application context. |
| `useDialogContext` | Inside the dialog: `request` (the shown input) and `closeDialog`. |
| `closeDialog`, `CloseDialog` | Takes a result and an optional value. Hides the dialog and resolves show. |
| `DialogProps` | The `closeDialog` prop that every `useDialog` component also receives, for components that take it as a prop rather than from context. |
| `DialogResponse`, `ShowDialog`, `DialogContextContent`, `UseDialogOptions` | The `[result, value?]` pair, the show function type, the context object type and the options type. |
| `DialogContext`, `DialogSliceScope` | The context and scope wrapper `useDialog` provides; only for a host built without `useDialog`. |
| `useDialogSliceLocation` | The slice location of the enclosing tracked dialog, for shared dialog chrome. Empty elsewhere. |
| `DialogButtons` | `Ok`, `OkCancel`, `YesNo`, `YesNoCancel`. |
| `DialogResult` | `None`, `Ok`, `Yes`, `No`, `Cancelled`. There is no `Cancel` member. |

### `Dialog` props

`Dialog` takes a required `title`, plus `subtitle`, `buttons` and button labels, `isValid`, `isBusy`, the `onConfirm`, `onCancel` and `onClose` callbacks, `refusalFeedback`, `initialFocus`, `visible`, the dismissal switches, `placement`, sizing and `pt` parts, and header actions. See [Dialog props](references/dialog-props.md) for each one, its values and its types.

### Provider settings for dialogs and toasts

| Setting on `CratisComponentsProvider` | What and when |
| --- | --- |
| `dialogHeaderActions` | A renderer mounted for every dialog, so it can use hooks. It receives the dialog's `DialogHeaderContext` (`dialogId`, `title`, `isCommandDialog`, `sliceLocation`) and returns `null` to show nothing. Set it as a prop or in `value`. |
| `messages.dialog` | App-wide `ok`, `cancel`, `yes`, `no`, `close` and `refused` labels. |
| `messages.notifications` | App-wide `dismiss` and `region` labels. |
| `icons.close` | App-wide glyph for the dialog and toast close buttons. |
| `toaster` | `true` mounts the toaster with its defaults; an object passes `Toaster` props. |

### Notifications

| API | What and when |
| --- | --- |
| `Toaster` | Mount one manually instead of the provider's `toaster`, never both. Props: `position` (`top-left`, `top-center`, `top-right` (default), `bottom-left`, `bottom-center`, `bottom-right`), `limit` (newest 3 by default), `timeout` (6 seconds by default), `dismissAriaLabel`, `regionAriaLabel` and `pt` (`region`, `toast`, `icon`, `content`, `title`, `description`, `close`, `action`). |
| Toaster names | Close button: `pt.close`'s `aria-label`, else `dismissAriaLabel`, else `messages.notifications.dismiss`, else "Dismiss". Region: `regionAriaLabel`, else `messages.notifications.region`, else "Notifications"; `pt.region` cannot set it. |
| `toast` | Called directly, shows a toast with the normal severity. Returns the toast id. |
| `toast.success`, `info`, `warn`, `error`, `secondary`, `contrast` | Show a toast with that severity. |
| `toast.update` | Change an existing toast by id. |
| `toast.dismiss` | Remove one toast by id, or every toast when no id is given. Runs `onDismiss`. |
| `toast.promise` | Shows the `loading` options as a loading toast, then replaces them with the `success` or `error` options, each optionally a function of the outcome. Neither sets a severity, so include one. A missing option, or one returning nothing, dismisses the toast. Returns the result; rethrows a rejection. |
| Toast options | `id` (replaces a toast with that id), `title`, `description`, `severity`, `action` (button attributes such as `children` and `onClick`), `dismissible` (false removes the close button), `loading`, `icon`, `render` (a custom body inside the standard frame), `duration` (0 keeps the toast until it is dismissed), `group` and `data` (metadata for custom surfaces and callbacks), `onDismiss`, `onTimeout`. |
| `toastCommandResult` | Maps a command result to a toast. Success shows a success toast. Not authorized shows a warning. Invalid shows an error that lists the validation messages. An exception shows an error with a generic title, never the exception text. Any other failure shows no toast, so add your own. Returns true only on success. |
| `toastCommandResult` options | `successTitle`, `successDescription`, `showSuccess` (false suppresses the success toast), `unauthorizedTitle`, `validationTitle`, `validationDescription` (a string, or a function of the validation results; an empty result gives a title-only toast) and `exceptionTitle`. The default titles are English; pass titles in a localized application. |
| `setToastDispatch` | Routes every `toast` and `toastCommandResult` call to your own `ToastDispatch` (`show` for the plain call, plus `update`, `dismiss`, `promise` and each severity), for tests, logging or another notification system. Returns a cleanup that restores the previous dispatch. Installed dispatches stack. |
| `subscribeToToasts`, `getToastSnapshot`, `ToastRecord` | Read the queue for a custom rendering surface. That surface then owns announcements, dismissal and timeouts. |
| `ToastOptions` (alias `ToastType`), `ToastId`, `ToastSeverity`, `ToastPromiseOptions`, `ToastFunction`, `ToasterProps`, `ToasterPosition`, `ToasterPassThrough`, `ToastCommandResultOptions` | Types for the above. |

### Off-path

- **Renderer adapter authors:** `CratisDialogHost`, `CratisDialogHostDismissal`, `CratisDialogDismissSource` and `CratisDialogSlotProps` describe the dialog slot that an adapter implements. See `cratis-components-theme-application`.
- **View models:** `IDialogs` (`show` for a custom dialog by its request, `showConfirmation`, `showBusyIndicator`) and the view-model `useDialog`, which also takes the request type. See `cratis-arc-react-separate-view-model`.

## Verify

- Walk each dialog with the keyboard: open it, tab through it, confirm, then reopen it and cancel through every enabled path (No, X, Escape, backdrop). Check where focus lands after each; `cratis-components-accessibility` covers focus and announcement fixes.
- Make the busy work throw, and confirm that the indicator still closes. Start two overlapping blocking jobs: the indicator stays until both finish.
- Execute with the server stopped, and with a request that cannot be built: each shows an error toast that does not promise a retry.
- Move focus to a toast's close button, check its accessible name, and activate it.
