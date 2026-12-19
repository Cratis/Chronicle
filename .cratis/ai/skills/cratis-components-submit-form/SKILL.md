---
name: cratis-components-submit-form
description: Use when a screen collects input for a generated Arc command and submits it with Cratis Components — a create or edit dialog, an inline form, a multi-step wizard, generated fields, typed field controls, seeding values, validation timing, confirming before execution or controlling what closes the dialog. For one Save/Discard across independent command editors use cratis-arc-react-bind-slice (CommandScope). Not for a plain yes/no, busy or non-command dialog (use cratis-components-coordinate-feedback).
compatibility: Requires react, @cratis/components, @cratis/arc.react and @cratis/fundamentals.
---
<!-- cratis-ai-managed: skills/cratis-components-submit-form/SKILL.md -->

# Collect and submit a generated command

## Contents

- What the form surfaces are
- When to use which surface
- Default path
- How it behaves at runtime
- Capability catalog
- Limits and alternatives
- Verify

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. These are frontend components, so the TypeScript reference applies whatever language the backend uses. Names are illustrative (`RegisterSensor`, `name`, `zoneId`); use the application's domain language.

## What the form surfaces are

A command form owns **one instance of a generated command proxy** (the class the proxy generator emits for a backend command). Fields bind to that instance's properties through a property accessor; the form validates the instance, runs it and maps the command result back onto the fields. Arc React supplies the form engine (`CommandForm`); Cratis Components supplies containers around it (`CommandDialog`, `CommandStepper`, `StepperCommandDialog`), generated forms (`AutoCommandForm`, `AutoCommandFields`) and seventeen typed fields.

Submitting requests a state change. Success means the command was accepted, not that a read model shows it yet; lists update through their own observable query.

## When to use which surface

| Situation | Use |
| --- | --- |
| Create or edit from a screen, closing on success | `CommandDialog` opened with Arc's `useDialog` (default) |
| Input that lives on the page | `CommandForm` with Components fields and a native submit button |
| One command gathered over several stages, in a modal | `StepperCommandDialog` with one `StepperPanel` per step |
| The same, embedded in a page | `CommandStepper` |
| A command whose properties map one-to-one to default editors | `AutoCommandForm`, or `AutoCommandFields` inside a form or dialog |
| Yes/no question, busy indicator, dialog returning a non-command value | `cratis-components-coordinate-feedback` (where installed) |

Every container already creates a `CommandForm` and its instance. Never nest `CommandForm` or `AutoCommandForm` inside a container: the inner form has its own instance, so its fields never reach the command that runs.

## Default path

1. Read the generated command: each property's name, type and whether it is optional. Done when you know which values the person types and which the screen already knows (ids, parent ids, the selected row, an intended `false` or `0`).
2. Write a dialog component that renders `CommandDialog` with `command` (the proxy type), `title` and `okLabel`. Capture the known values once per opening and pass them as `initialValues`; create a new identifier there. Done when every non-optional property the person does not type has a value.
3. Add one field per typed property, bound with an accessor that reads one top-level property and given a `title`; pick the field by property type (see Fields). Done when every accessor names a real property of the proxy.
4. Open it from the owning screen with `useDialog`: render the returned wrapper once beside the trigger and call `show`, passing input props for an edit. Done when the dialog opens with the seeded values.
5. Add no submit handler. OK runs the command, closes on success and stays open on failure with server messages on the fields. Add `onSuccess` only for an effect the caller owns. Done when Verify passes.

Choose `CommandForm` instead when the input stays on the page: put the same fields and a submit button inside it, and decide in `onSuccess` what follows (clear, navigate, confirm).

## How it behaves at runtime

**Values.** The instance starts from the proxy's own defaults. On mount four seed layers merge, each overriding the previous: `currentValues`, the population query, a field's `currentValue`, then the defined keys of `initialValues`; give each property one source. `initialValues` and a field's `currentValue` are seeds and the change-tracking baseline: `undefined` supplies nothing, and changing them after mount does not repopulate. `populateFromQuery` or `populateFromObservableQuery` names a single-instance query matched by property name; resolved values seed the baseline and re-seed it when they change, overwriting an edit of that property (a query returning many items throws). A field's pure `initialValue` maps the result instead; changing its stable `populationKey` (such as the locale) recomputes it, a new callback alone does not. `currentValues` is a reactive overlay: every later change is written without moving the baseline, so a late load that must count as unchanged needs query population or a newly mounted form with `initialValues`; a present key holding `null` or `undefined` clears the property, an absent key is left alone. Then the person types. A field's displayed default (empty text, unchecked box, `0`) is not a command value: an unset non-optional property keeps the form invalid, so seed an intended `false`, `0` or empty value through `initialValues`.

**Validation.** The form silently runs the command's client validation on mount and after every change, and counts as invalid until the first run finishes. That result gates submission: confirm stays disabled while a required value is missing, a client rule fails, `onFieldValidate` returned a message, `isValid` is false or a submission runs. `validateOn`, `validateOnInit` and `validateAllFieldsOnChange` only decide **when messages appear**. Server-only rules surface while editing only with `autoServerValidate`; executing always runs server validation.

**Submission in the Components containers.** Confirm (or Submit) starts a busy state: the primary button shows a spinner and dialog dismissal is blocked. `CommandDialog` makes fields inert; steppers keep fields editable unless `confirmBeforeExecute` is set and disable Next and Submit (`StepperCommandDialog` also Previous and Cancel). Then, in order:

1. `onBeforeExecute` — sync or async, must return the values; a missing return keeps the current values with a warning; a throw stops everything.
2. `confirmBeforeExecute` — executes only on literal `true`. Any other answer, or values changed while it was pending, skips execution with no result callback; a throw or rejection also skips it and goes to `onException` (logged when absent).
3. The command runs; busy ends; result callbacks are awaited.
4. Success: `onSuccess(response)`, then the close decision. Failure: `onFailed`, then as they apply `onException`, `onUnauthorized`, `onValidationFailure`; the result is applied to the fields and the container stays open. In `CommandDialog` only, a validation refusal is announced (`validationAnnouncement`) and focus moves to the first invalid field; steppers just show the messages.

On `CommandDialog` and `StepperCommandDialog`, `formRef`'s `execute()` runs this same submission (transform, confirmation, result callbacks, close on success). On a standalone `CommandStepper` it reaches the inner form and skips the stepper's transform and confirmation; use the stepper's Submit. Prefer the containers' own buttons, relabelled.

A callback that throws or rejects stops the chain: no later callback, no field messages, no close; the command outcome stands.

**Inline `CommandForm`.** It renders a native form: a submit button inside it runs it, as does `execute()` on `formRef` (see Inline CommandForm in your language reference). There is no validity gate: only a custom field error blocks before the transform; the command's own client validation then refuses invalid values without a request. `onBeforeExecute` is synchronous and there is no `confirmBeforeExecute`. The result is published to the form first, then callbacks fire unawaited. `execute()` resolves with the result, including refusals and server exceptions; a throw (for example in the transform) rejects it and shows nothing, so catch it. An `onFieldValidate` message blocks execution and reports through `onFailed` and `onValidationFailure`. Nothing closes or resets. Field errors, a summary of results no field claims, and the safe `exceptionMessage` render inside the form unless `showErrors` is false — never raw exception text.

**Closing.** `CommandDialog` closes through the surrounding `useDialog` context:

- After success: with `onConfirm` it closes only when that returns literal `true`; otherwise `onClose(Ok)` closes unless it returns `false`; with neither it closes. The gate always receives Ok, but the opener receives the pressed button's result: Ok, or Yes with a Yes/No footer, so test both. The automatic close passes no value; to return one, call the dialog context's close with Ok and the value from `onSuccess`.
- No (Yes/No footers) never runs the command: `onCancel`, else `onClose(No)`, decides, and the opener receives No.
- Cancel, header close, Escape, backdrop: `onCancel` closes only on `true`; otherwise `onClose(Cancelled)` closes unless it returns `false`.
- Failure or a refused confirmation never closes. A close veto does not undo a successful command.
- Without `useDialog` nothing closes itself: render the dialog conditionally and hide it from `onSuccess` and `onCancel`.

**Steps.** Each element child of a stepper is one step: use one `StepperPanel` per step with a distinct `header`, and put each bound property on exactly one step. Next is refused while the current step shows field errors; moving back is always allowed. `StepperCommandDialog` closes like `CommandDialog`; `CommandStepper` stays in place after success, so navigate or reset from `onSuccess`; it has no Cancel button or `onCancel`, so the page supplies the way out. Both use the same transform, confirmation and callback sequence. Keep the built-in navigation and relabel it. Step rules, Submit visibility and styling attributes: see Several steps in your language reference.

**Binding.** Fields bind wherever they render inside the form, including inside layout elements and custom components. A field binds one top-level property: a nested accessor binds its first member, and `fieldName` is a literal property name for a computed accessor. Edit an object-valued property with one custom field (see Nested data in your language reference). Server validation results map to fields by member name; results no field claims go to the summary.

## Capability catalog

Fields and generation come from Components' form entry point, containers from its dialog entry point, and the form engine, hooks and custom-field helpers from Arc React's commands entry point (see Imports in your language reference). Arc React's plain fields have clashing names; import fields from Components.

### Form options (every container)

| Option | What and when |
| --- | --- |
| `command` | Required generated command type. |
| `initialValues` | Seed and change baseline: ids and values the person does not type. |
| `currentValues` | Reactive overlay for changing or cleared values; never the baseline. |
| `populateFromQuery`, `populateFromObservableQuery`, `populateFromQueryArgs` | Seed an edit form from a single-instance snapshot or observable query and its arguments. |
| `onFieldValidate` | Synchronous check on each field change; return a message to show and block submit, nothing to clear. Not run on mount. |
| `onFieldChange` | Notified per change with old and new value and that field's validity. |
| `onBeforeExecute` | Transform values just before execution and return them; never for required values (validation already ran). |
| `onSuccess` | Receives the command response. |
| `onFailed`, `onException`, `onUnauthorized`, `onValidationFailure` | Failure callbacks; for a failed command result the applicable ones run in that order. A declined `confirmBeforeExecute` calls none; one that throws calls only `onException`, with no command result. Signatures: `onFailed(result)` (the whole result, including `correlationId`), `onException(messages, stackTrace)` (no result), `onUnauthorized()`, `onValidationFailure(validationResults)`. Log exception diagnostics; never show them. |
| `formRef` | Handle with `execute()` and live `isExecuting`, `isValid`, `isAuthorized`, `validation`; run the form from outside it. |
| `onStateChange` | Called when execution, validity, authorization or the validation snapshot changes. |
| `showTitles`, `showErrors` | Field titles; errors, summary and exception panel (both default on). |
| `exceptionMessage` | Safe, localized text shown when the command throws. |
| `validationSummaryComponent`, `exceptionDisplayComponent` | Replace the summary (a visible one needs an alert role) or the exception panel. |
| `validateOn` | `blur` (default), `change` or `both`. |
| `validateOnInit` | Show messages on open, for an edit over possibly invalid data. |
| `validateAllFieldsOnChange` | Show every field's message after any change. |
| `autoServerValidate`, `autoServerValidateThrottle` | Server validation while editing; throttle in milliseconds (default 500). |
| `fieldContainerComponent`, `fieldDecoratorComponent`, `errorDisplayComponent`, `tooltipComponent`, `errorClassName`, `iconAddonClassName` | Replace or style field chrome. |

`CommandFormDefaults` sets the presentation and validation options (`showTitles` through `iconAddonClassName`) for a subtree; inner values override outer, explicit props override both.

### `CommandDialog`

Every form option, plus: `title` (required); `subtitle`; `okLabel`, `cancelLabel`, `yesLabel`, `noLabel` (fall back to provider messages); `confirmBeforeExecute` (approval after validation, before execution); `onConfirm`, `onCancel`, `onClose` (close gates); `isValid` (extra gate — can only disable); `validationAnnouncement` (localized refusal text); `initialFocus` (`Confirm` default, `Cancel` or `Content` for a destructive command already valid on open); `buttons` (`DialogButtons.OkCancel` default, `Ok`, `YesNo`, `YesNoCancel`; custom footer content does not run the command; `null` removes the footer); `visible` (controlled, without `useDialog`); `placement` (`center` default, `start`/`end` sheet); `width` (default 450px), `style`, `contentStyle`, `className`, `pt`; `dismissable` (on with predefined buttons, off with a custom or no footer), `dismissOnOutsideClick`, `closeOnEscape`, `showCloseButton`, `closeIcon`, `closeAriaLabel`; `headerActions`, `hideGlobalHeaderActions`, `sliceLocation` (per-dialog and provider-registered header actions).

### Steppers

- **Shared step options:** `linear` (default on), `orientation` (`horizontal` default or `vertical`), `headerPosition` (`top` default or `bottom`), `start`, `end`, `onChangeStep` (zero-based `index`), `pt`; plus `onBeforeExecute` and `confirmBeforeExecute`.
- **`StepperPanel`:** `header` and the step's fields.
- **`CommandStepper`:** every form option, plus `showNavigation`, `showSubmit` (both default on), `nextLabel`, `previousLabel`, `okLabel`, `isBusy` (host work: disables Previous, Next and Submit only, not headers or fields), `onStepErrorsChange` (per-step error flags).
- **`StepperCommandDialog`:** every form option, plus `title` (required), `okLabel`, `nextLabel`, `previousLabel`, `showCancel`, `cancelLabel`, `onConfirm`, `onCancel`, `onClose`, `isValid`, `visible`, `width` (default 600px), `style`, `contentStyle`, `headerActions`, `hideGlobalHeaderActions`, `sliceLocation`, and `dialogClassName`, `dialogPt` to style the outer dialog.

### Fields

Every field takes the binding options (`value` accessor, `title`, `required`, `currentValue`, population options and more) plus `className` and `pt`. Examples, nested data, custom fields and no-effect options: see Fields in your language reference.

Seventeen fields, by bound type: text (`InputTextField`, `TextAreaField`, `PasswordField`), number (`NumberField`, native, clearing writes 0; `NumberInputField`, locale-aware; `SliderField`; `RatingField`), boolean (`CheckboxField`, `ToggleSwitchField`), choice (`DropdownField` and `RadioGroupField`, which require options plus value and label keys; `MultiSelectField`, an array; `RadioButtonField`, one radio needing a shared name and its own value), date (`CalendarField`, Date or null), `ChipsField` (string array), `ColorPickerField` (hex without `#`) and `GuidField` (Fundamentals Guid typed as text). Every field's own options, value types and required keys: see Field options in your language reference.

### Generation, composition and extension

- **`AutoCommandForm`:** every form option plus `exclude` and `footer` (put the submit button there). Strings get `InputTextField`, numbers `NumberField`, booleans `CheckboxField`, dates `CalendarField`; other types (nested objects, arrays) get no field. Titles come from property names (`dueDate` → "Due Date"). `exclude` hides only the editor: seed an excluded or unprovided non-optional property through `initialValues`.
- **`AutoCommandFields`:** generated fields inside an existing `CommandForm` or `CommandDialog`; `exclude`, `currentValues`. Not inside steppers.
- **`registerFieldTypeProvider`:** add a provider (`canHandle` over the property descriptor, `component`); newest wins, so it overrides a default. `GuidField` is opt-in this way. `resolveFieldTypeProvider` looks one up; `clearFieldTypeProviders` is for specs only.
- **`CommandForm.Column`:** as direct children of the form, columns sit side by side only with PrimeFlex-style utility CSS loaded; anywhere else, place them in your own grid or flex container.
- **`ValidationSummary`, `ValidationMessage`:** render results no field claims, or one property's message, where you place them.
- **`useCommandInstance`, `useCommandFormContext`, `useIsCommandExecuting`, `useSetCommandResult`:** from a child, read the instance, state and busy flag, or publish a result. Context operations: `setCommandValues` writes the given keys without re-validating (drive `currentValues` when validity must follow); `setCustomFieldError` blocks submission until cleared with an empty value; `validation` reports per channel (client, server) whether a verdict is pending, `current`, `stale` or `unvalidated` and `valid`, `invalid` or `error`; trust `isValid` only from a current, non-pending verdict, and only as a preflight.
- **`asCommandFormField`:** turn a controlled component into a bound field (`defaultValue`, `extractValue`, `groupRole` for multi-input groups). `withCommandFormFieldBinding` (already applied by `asCommandFormField`) lets a hand-marked field bind behind an opaque component; `markAsCommandFormField`, `markAsCommandFormColumn`, `isCommandFormField`, `isCommandFormColumn` mark or recognize hand-rolled fields and columns.
- **`usePopulateFromQuery`, `usePopulateFromObservableQuery`:** the population behaviour as hooks.
- **`applyBeforeExecute`:** the containers' transform guard, for a custom container.

## Limits and alternatives

- Steppers have no auto-generated fields; declare them per panel.
- A refused command needs a correction (validation) or a caller with permission (authorization), never a silent retry or a second command on close.
- For a destructive or Enter-armed dialog choose `initialFocus` per `cratis-components-accessibility` (where installed). For translated server messages, send the locale through Arc's request headers and return member names with each rule.

## Verify

1. An empty required field keeps confirm disabled; the message appears per `validateOn`.
2. A valid draft submits once; a server rejection shows on the field and the dialog stays open with the draft.
3. Success closes the dialog (or runs the inline host's follow-up), and the list shows the result through its query.
4. For an edit: change a value, rerender the opener, submit — the command carries the typed value and the original id.
5. Escape, Cancel and OK keep focus usable after close; if focus is lost, focus the launcher after `show` resolves.
