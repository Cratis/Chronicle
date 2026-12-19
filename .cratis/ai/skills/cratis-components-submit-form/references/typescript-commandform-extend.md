<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript-commandform-extend.md -->
# Extend and customize an inline CommandForm in TypeScript

## Contents

- Extend the form
- Autosave (edge case)
- Validation state
- Presentation and shared defaults


## Extend the form

Everything that reads or submits the form's values sits beneath the form and uses the form's own instance: `useCommandInstance()` or `useCommandFormContext()` inside, `formRef` outside an inline form. The reading hooks work the same inside `CommandDialog` and the steppers; submitting differs by container. On `CommandDialog` and `StepperCommandDialog`, `formRef.current?.execute()` runs the dialog's own submission and is safe. On a standalone `CommandStepper` the handle reaches the inner form and skips the stepper's transform and confirmation, so submit only through the stepper's built-in Submit. Calling `UpdateSite.use()` or `useCommand(UpdateSite)` beside the form creates a second instance; executing it can submit different values from those on screen.

**Computed display.** A descendant reads the instance and renders the derived value. It re-renders as fields change. The value is display-only: it is not a command property and the backend stays authoritative.

```tsx
function InvoicePreview() {
    const invoice = useCommandInstance<CreateInvoice>();
    return <output aria-live="polite">Total: {(invoice.quantity * invoice.unitPrice).toFixed(2)}</output>;
}
```

A derived value the command validates must be on the instance before submission, from the start. Seed it alongside its inputs wherever those are prefilled (in `initialValues`, or returned by the populating query), and recompute it in the form's `onFieldChange` when an input changes; `onFieldChange` does not run for prefilled values, so a form that only recomputes can open invalid and stay that way. Two checks are involved. A dialog or stepper disables Submit while the form is invalid, and that gate is evaluated on the values as they stand, before `onBeforeExecute` ever runs. The command's own validation runs at execution, after the synchronous transform. So on a dialog or stepper, reserve `onBeforeExecute` for submit-time transforms that do not affect validity.

**Dependent dropdown.** The dependent field is a descendant that reads the controlling property from `useCommandInstance()`, loads its options for that value and shows them only when they belong to the current value. A failed load publishes an empty list and an error for that value. Clear the dependent property in the form's `onFieldChange` when the controlling one changes. `loadCities` is the application's own loader; keep its identity stable.

```tsx
type Option = { id: string; name: string };

function CityField({ loadCities }: { loadCities: (country: string) => Promise<Option[]> }) {
    const { country } = useCommandInstance<SaveLocation>();
    const [loaded, setLoaded] = useState<{ country: string; options: Option[]; error: string }>();

    useEffect(() => {
        let active = true;
        if (country) {
            void loadCities(country).then(
                options => { if (active) setLoaded({ country, options, error: '' }); },
                () => { if (active) setLoaded({ country, options: [], error: 'Cities could not be loaded.' }); }
            );
        }
        return () => { active = false; };
    }, [country, loadCities]);

    const current = country && loaded?.country === country ? loaded : undefined;
    return (
        <>
            <DropdownField<SaveLocation> value={location => location.city} title="City" options={current?.options ?? []}
                optionValue="id" optionLabel="name" />
            {current?.error && <p role="alert">{current.error}</p>}
        </>
    );
}
```

```tsx
<CommandForm<SaveLocation> command={SaveLocation} initialValues={{ country: '', city: '' }}
    onFieldChange={(location, field, oldValue, newValue) => {
        if (field === 'country' && oldValue !== newValue) location.city = '';
    }}>
```

An empty or failed option list protects nothing; the backend validates that the pair belongs together.

## Autosave (edge case)

An explicit Save is the default. Autosave is not built in, and the form does not prevent overlapping submissions; the application coordinates them:

- **Trigger on an edit.** Queue a save only for an actual edit: reset the timer from the form's `onFieldChange` when `oldValue !== newValue`. The callback can also run on blur with identical old and new values, which is not an edit. It does not run when the form applies initial or populated values or when `onBeforeExecute` changes values during a submission, so those never queue a save; do not add a value comparison that would pick them up. Never trigger on `hasChanges`: it stays `true` across many edits, so it cannot signal a new one. Do not trigger on `commandVersion` from `useCommandFormContext()` alone: it also advances when the form applies initial or populated values and on every submission that runs `onBeforeExecute`, so a save would queue the next save without any edit.
- **Serialize.** Run one save at a time and record which revision each save submitted. When a newer revision arrived during a save, save again afterwards.
- **Execute through the form.** On an inline `CommandForm`, call the context's `onExecute()` or `formRef.current?.execute()`, so callbacks, result display and the busy flag follow each attempt. Neither is an autosave path for a standalone `CommandStepper`: both reach the inner form and skip the stepper's transform and `confirmBeforeExecute`.
- **Handle failure.** Show it and offer a retry; do not resave a refused revision in a loop.
- **Clean up.** Clear the timer on unmount.

Report the last revision that succeeded as "accepted". Success means the backend accepted the command; it does not by itself establish that anything is durably stored, nor that a read model has caught up. Say "saved" only when the command handler's success contract guarantees persistence.

## Validation state

`validation` (from the context, the handle or `onStateChange`) has one snapshot per channel: `client` for rules run in the browser and `server` for rules run by asking the backend.

| Field | Values |
| --- | --- |
| `pending` | `true` while a validation is running or, for the server, waiting behind the throttle |
| `freshness` | `unvalidated` (no verdict), `stale` (the verdict describes earlier values) or `current` |
| `verdict` | `unknown`, `valid`, `invalid` or `error` (the attempt failed, so nothing is known about the rules) |
| `notRunReason` | Why the channel did not run: `unauthorized`, `missingHandler` or `serverValidationDisabled` |

- Treat the server's rules as passed only when `server.freshness` is `current` and `server.verdict` is `valid`.
- A `stale` or `pending` channel means "not known yet": show progress, not success.
- `serverValidationDisabled` means `autoServerValidate` is off; the server's verdict then arrives only with the executed command's result.
- The backend decides on execution whatever this state says. Use it for feedback, never as authorization.

## Presentation and shared defaults

- `showErrors={false}` hides field errors, the summary and the exception panel; place `ValidationMessage` yourself then.
- `exceptionMessage` is the safe text shown when the command throws; `exceptionDisplayComponent` receives `{ message }`, and `validationSummaryComponent` receives `{ validationResults }`.
- `fieldContainerComponent`, `fieldDecoratorComponent`, `errorDisplayComponent`, `tooltipComponent`, `errorClassName` and `iconAddonClassName` restyle field chrome; avoid announcing the same error twice.
- `formatValidationResult={(result, { fieldTitle, fieldName }) => text}` replaces the text shown for a validation result; set it on the form or in `CommandFormDefaults`. A field passes its name and, when it has one, its title; the summary passes an empty context. Branch on the result's `reason` and `reasonDetail`, never on `message`. Only the displayed text changes: callbacks receive the original results, and custom field errors are shown as supplied. For what the form shows by default, see `cratis-arc-react-bind-slice`, `references/typescript-localization.md`.
- `<CommandFormDefaults value={{ validateOn: 'both', showTitles: false }}>` sets these presentation and validation settings for a subtree; explicit props win.
