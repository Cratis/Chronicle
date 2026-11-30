<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/confirmation.md -->
# Confirm before executing or control what closes

Use `confirmBeforeExecute` when the user must approve a particular set of submitted values before the command runs. Return literal `true` only on approval. A refusal leaves the draft open and does not execute. Use `cratis-components-coordinate-feedback` for the shared confirmation UI and `cratis-components-accessibility` when the confirmation is destructive.

Leave the default close path in place for ordinary submissions. On success, `CommandDialog` calls `onSuccess(response)` before deciding whether to close. A supplied post-success `onConfirm` permits close only on literal `true`; without it, `onClose(DialogResult.Ok)` vetoes automatic close on `false`. A close veto does not undo the successful command. Do not use a post-success hook to ask permission to execute, and do not let a veto lead to a duplicate write.

For a noncommand response, open a plain `Dialog` with `useDialog` from `@cratis/arc.react/dialogs`; mount its returned wrapper once and read the request and close function with `useDialogContext`. Choose this when a command caller needs a custom dialog response: close manually. Close once via the typed Arc dialog context and return `false` from the post-success close gate to suppress automatic close. Check that the caller awaiting `show()` receives the intended result and response. For a custom content-only dialog, `buttons={null}` omits the footer; choose an explicit close affordance because the default in that case disallows Escape, backdrop and header dismissal.

Bind fields directly to command properties, such as `value={c => c.name}`. Wrap a custom control as a command field and mark it with `markAsCommandFormField`. Use `registerFieldTypeProvider` if auto-generation should select it; both helpers are exported from `@cratis/components/CommandForm`. Do not bypass the busy dismissal guard.
