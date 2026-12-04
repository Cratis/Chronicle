<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/wizard.md -->
# One submission across several steps

Use `StepperCommandDialog`, `CommandStepper` and `StepperPanel` from `@cratis/components/CommandDialog`. Choose the embedded `CommandStepper` when no dialog chrome is needed. Bind every field to the same command instance, with each property on one named step. Otherwise the user can be blocked by a validation error with no identifiable step to fix.

A linear header cannot jump. Invalid fields on the current step block forward progress, not Back. `onChangeStep` receives `{ index }` and describes an accepted move, not a request. Keep the built-in navigation when changing labels so that keyboard and click paths share the validation gate. On the last step, `StepperCommandDialog` shows Submit in the dialog footer only when the form is valid; the button is disabled while busy. The embedded `CommandStepper` keeps its built-in Submit visible on the last step but disables it while invalid or busy.

Set prerequisites in `initialValues`; apply late updates through `currentValues`. If `onBeforeExecute` transforms values, return them. `confirmBeforeExecute` must approve the submitted values with literal `true`; a stale approval is not approval for an edited draft. On refusal leave the draft available and do not bypass the busy dismissal guard. Style the outer dialog with `dialogPt` or `dialogClassName`. On either component, style the stepper root with `pt={{ root: { className: 'book-wizard' } }}`.

Give every step its own direct `StepperPanel` child. A fragment around multiple panels is one child, so it counts as one step; `{showDetails && <StepperPanel header="Details">…</StepperPanel>}` is fine. Use `validateOnInit` to show existing errors when opening an edit wizard on invalid values.
