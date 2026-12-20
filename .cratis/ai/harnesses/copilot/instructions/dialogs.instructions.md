---
applyTo: "**/*Dialog*.tsx"
profile: application
paths:
  - "**/*Dialog*.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/dialogs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Dialogs

- Build on Components `CommandDialog` for one command or `Dialog` for a custom result, never a hand-rolled modal, so focus, dismissal and theming stay consistent. See `cratis-components-submit-form`.
- Bind every input through a CommandForm field (`value={c => c.property}`) or a control wrapped with `asCommandFormField`; an unmarked child is not bound to the command.
- Seed required ids and non-optional booleans and numbers in `initialValues`: `onBeforeExecute` runs only after confirm, so values set there never enable it. Return the values from `onBeforeExecute`.
- On refusal keep the dialog open with the user's draft, so they correct it instead of retyping; run success effects in `onSuccess`. A supplied `onConfirm` closes only when it returns `true`, so omit it on `CommandDialog` unless the caller decides closing after success.
- Return a plain `Dialog`'s value with `closeDialog(result, value)` and set `isBusy` during its async work; an async callback does not block another activation.
- Set `initialFocus={DialogInitialFocus.Cancel}` for a destructive command, because confirm gets initial focus and `Enter` runs it. See `cratis-components-accessibility`.
