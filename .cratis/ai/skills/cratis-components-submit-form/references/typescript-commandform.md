<!-- cratis-ai-managed: skills/cratis-components-submit-form/references/typescript-commandform.md -->
# Inline CommandForm in TypeScript

- [`typescript-commandform-extend.md`](typescript-commandform-extend.md) — read when extending the form, autosaving, reading validation state or setting shared defaults.


`CommandForm`, its hooks and display components import from `@cratis/arc.react/commands`; fields import from `@cratis/components/CommandForm`. Names are illustrative.

## Edit form on a page

Populate from a **single-item** query whose properties match the command by name; a collection query throws `QueryReturnsMultipleInstances`. Nothing closes or resets after success, so decide the follow-up in `onSuccess`.

```tsx
<CommandForm<UpdateSite> command={UpdateSite} populateFromQuery={SiteById}
    populateFromQueryArgs={{ siteId }} validateOn="both" onSuccess={() => setEditing(false)}>
    <CommandForm.Column>
        <InputTextField<UpdateSite> value={site => site.name} title="Name" />
    </CommandForm.Column>
    <button type="submit">Save</button>
</CommandForm>
```

`onBeforeExecute` is synchronous here: mutate and return the instance, never a spread copy.

## Columns

How `CommandForm.Column` is laid out depends on where it sits.

- **Direct child of the form.** As soon as one direct child is a column, the form wraps all its children in one row with the classes `flex flex-column md:flex-row gap-3`, gives each column `flex flex-column gap-3 flex-1`, and gives every other direct child a full-width row. Those are PrimeFlex utility classes. Neither Arc nor Components ships them and a PrimeReact theme does not include them, so load PrimeFlex or define equivalent rules in the application's CSS. Without them the columns stack and the gaps are missing; nothing fails. With them, columns stack below the `md` breakpoint and sit side by side above it.
- **Anywhere deeper**, for example inside your own `div` or inside `CommandDialog`: the column is only a full-width vertical stack of its fields. Position it with your own container. Fields in it still bind.

Without utility CSS, skip `CommandForm.Column` and put the fields in a CSS Grid container inside the form, for example `<div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 16rem), 1fr))', gap: '1rem' }}>`. Fields bind at any depth, so the grid needs no column wrapper.

## Submit from outside the form

Pass a stable ref from `useRef<CommandFormHandle>(null)` as `formRef` and call `formRef.current?.execute()`; it applies the same gates as the form's own submit. `onStateChange` receives `{ isExecuting, isValid, isAuthorized, validation }` and accepts an inline function; use it to disable the outside button while executing or invalid. Calling the command instance's own `execute()` bypasses the form's custom-error gate; do not.

## The execute() result

`formRef.current.execute()` has two kinds of outcome. A refusal is returned: the promise resolves to a command result whose `isSuccess` is `false`. A broken execution is thrown: the promise rejects. Branch on the result to detect a refusal; `try`/`catch` never sees one.

The form calls its callbacks before the promise resolves but does not await them. An `async` callback is still running when `execute()` resolves, and its rejection is not reported through `execute()`; handle errors inside it.

| Outcome | Result | Callbacks, in order |
| --- | --- | --- |
| Succeeded | `isSuccess` is `true`; `response` holds the response | `onSuccess(response)` |
| Refused or failed by the server | `isSuccess` is `false`; read `isValid` with `validationResults`, `isAuthorized`, and `hasExceptions` with `exceptionMessages` | `onFailed(result)`, then as they apply `onException`, `onUnauthorized`, `onValidationFailure` |
| Stopped by a custom field error | A validation failure with one result per custom error; nothing was sent | `onFailed(result)`, then `onValidationFailure` |

A transport failure, such as a lost connection, also resolves to a failed result with the cause in `exceptionMessages`; it does not reject the promise. The promise rejects in two cases: your own code throws synchronously, in `onBeforeExecute` or in a callback, or the command instance has no `execute` method, which means the form was given something other than a generated command. The form shows nothing for a rejection, so catch it.

The handle also exposes `isExecuting`, `isValid`, `isAuthorized` and `validation` as live values. Read them in an event handler; for rendering use `onStateChange`, which reports the same four.

## Inside the form

- `useCommandInstance<UpdateSite>()` reads the form's command instance from a child; never construct a second command (see Extend the form in [Extend and customize an inline CommandForm](typescript-commandform-extend.md)).
- `useCommandFormContext<UpdateSite>()` exposes the form's state and operations; it throws outside a form.
- `useIsCommandExecuting()` returns the busy flag, e.g. to disable the submit button.
- `<ValidationMessage<UpdateSite> value={site => site.name} />` shows one property's message where you place it; `ValidationSummary` is the default display for results no field claims.

## Context operations

`useCommandFormContext<UpdateSite>()` returns the form's state and these operations:

| Member | Use |
| --- | --- |
| `commandInstance` | The form's command instance; read values from it |
| `setCommandValues(values)` | Set the command properties present on `values` from code, such as a computed default; other properties keep their values |
| `getFieldError(propertyName)` | The message shown for one property: a custom error first, otherwise the command result's message for it |
| `setCustomFieldError(fieldName, message)` | Add a client-side error that blocks execution; pass `undefined` to clear it |
| `validateCustomFieldErrors?.()` | Run only the custom-error gate, for a wrapper that submits itself; returns the refusal or `undefined` (also on `formRef`) |
| `commandResult` | The last result applied to the form |
| `setCommandResult(result)` | Apply a result from code; `useSetCommandResult()` returns the same function |
| `isValid`, `isAuthorized`, `isExecuting` | The same flags `onStateChange` reports |
| `validation` | The validation state below |

Use `setCustomFieldError` for a rule only the client can check, such as two fields that must agree. While any custom error is set, `isValid` is `false` and `execute()` stops before sending.
