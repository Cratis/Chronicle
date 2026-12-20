<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-commands.md -->
# Commands in React

## Contents

- Execute an action
- Classify a refusal
- Edit against a baseline
- Validate without executing
- Read next



`ScheduleVisit`, `RenameVisit` and their properties are illustrative; use the application's generated commands, imported from the module the generator emitted (`./proxies` below).

## Execute an action

```tsx
import { useState } from 'react';
import { ScheduleVisit } from './proxies';

export function ScheduleButton({ siteId, date }: { siteId: string; date: Date }) {
    const [command] = ScheduleVisit.use();
    const [status, setStatus] = useState('');
    const [busy, setBusy] = useState(false);

    const schedule = async () => {
        setBusy(true);
        try {
            command.siteId = siteId;
            command.scheduledFor = date;
            const result = await command.execute();
            setStatus(result.isSuccess ? 'Visit scheduled.' : describeRefusal(result));
        } catch {
            setStatus('The request did not complete. Check the list before retrying.');
        } finally {
            setBusy(false);
        }
    };

    return <>
        <button disabled={busy} onClick={schedule}>Schedule visit</button>
        <p role="status">{status}</p>
    </>;
}
```

**Busy state without your own flag:** `const { isExecuting } = useCommandExecutionState(command)` (from `@cratis/arc.react/commands`) is true from the first `execute()` in flight until the last one settles, whether it succeeds or fails; `validate()` does not set it. It reports pending work only, so take success or failure from the result. Outside a `CommandForm`, use it instead of the `busy` state above when the button only needs disabling.

`ScheduleVisit.use({ siteId })` seeds initial values; the returned `setCommandValues(values)` assigns several properties at once and `clearCommandValues()` empties them.

## Classify a refusal

```ts
import { CommandResult } from '@cratis/arc/commands';

export function describeRefusal(result: CommandResult<unknown>): string {
    if (result.isSuspended) return 'Scheduling is temporarily suspended.';
    if (result.isNotAvailable) return 'Scheduling is not available.';
    if (!result.isAuthorized) return 'You are not allowed to schedule visits.';
    if (result.isMissingHandler) return 'Scheduling is not available.';

    const findings = result.validationResults;
    if (findings.some(finding => finding.reason === 'concurrencyViolation' && ['ReadChanged', 'ReadIncomplete'].includes(finding.reasonDetail ?? ''))) {
        return 'What you read changed before saving. Nothing was saved; review it and submit again.';
    }
    if (findings.some(finding => finding.reason === 'concurrencyViolation')) {
        return 'The visit changed while you were working. Review it and try again.';
    }
    if (result.isRetryable) return 'Try again in a moment.';
    if (!result.isValid && findings.some(finding => finding.members.includes('scheduledFor'))) {
        return 'Choose another date.';
    }
    return 'The visit could not be scheduled.';
}
```

A result has `isSuccess`, `isAuthorized`, `isValid`, `hasExceptions`, `validationResults`, `exceptionMessages`, `exceptionStackTrace`, `authorizationFailureReason`, `isRetryable`, `errorCode`, `isMissingHandler`, `isNotAvailable`, `isSuspended`, `response` (typed, only on success) and `correlationId`. Each finding has `severity`, `message`, `members` (property names, for matching fields), `reason` and `reasonDetail`.

The `reason` of a finding is one of `rule`, `concurrencyViolation`, `constraintViolation`, `validatorFailed`, `dependencyUnavailable`, `malformedRequest` or `frameworkFailure` (`concurrencyViolation` and `constraintViolation` come with Chronicle); `reasonDetail` narrows it. Treat an unknown reason as `rule`. Use them to select application-approved copy: branch on `reason` and `reasonDetail` (the client's own check for an unset required property gives `rule` with `reasonDetail` `Required`; a rule authored on the server that rejects a missing value need not carry that detail, so match it by `members`), never on the message text, which changes with wording and language. Exception messages and stack traces are diagnostics.

The result also chains callbacks for simple cases:

```ts
(await command.execute())
    .onSuccess(() => setStatus('Visit scheduled.'))
    .onValidationFailure(findings => showFieldErrors(findings))
    .onUnauthorized(() => setStatus('You are not allowed to schedule visits.'))
    .onException(() => setStatus('The visit could not be scheduled.'));
```

Each callback runs only when its condition holds and returns the result for further chaining: `onSuccess(response)`, `onFailed(result)` (any unsuccessful result), `onValidationFailure(findings)`, `onUnauthorized()`, `onNotAvailable()`, `onSuspended()` and `onException(messages, stackTrace)`. Several can fire for one result, so use the ordered classification above when exactly one message must win.

### Save despite warnings

Each finding has a `severity` (`ValidationResultSeverity` from `@cratis/arc/validation`: `Information`, `Warning`, `Error`). Findings up to the allowed severity do not block:

```ts
import { ValidationResultSeverity } from '@cratis/arc/validation';

let result = await command.execute(ValidationResultSeverity.Information);
const onlyWarnings = !result.isValid && result.validationResults.every(finding => finding.severity === ValidationResultSeverity.Warning);
if (onlyWarnings && await confirmWarnings(result.validationResults)) {
    result = await command.execute(ValidationResultSeverity.Warning);
}
```

`execute(undefined, true)` is the shorthand that ignores warnings. Errors block by default: `Error` as the allowed severity lets them through only when the backend allows that for the command or the host. A blocking severity fixed by the generated command or the server cannot be relaxed from the client.

## Edit against a baseline

```tsx
const [command] = RenameVisit.use();

useEffect(() => {
    command.setInitialValues({ visitId: visit.id, title: visit.title });
}, [visit.id]);

<input aria-label="Title" value={command.title ?? ''} onChange={event => { command.title = event.target.value; }} />
<button disabled={!command.hasChanges} onClick={() => command.execute()}>Save</button>
<button disabled={!command.hasChanges} onClick={() => command.revertChanges()}>Undo</button>
```

Seed the baseline once per key; never let a later query emission overwrite a draft the user has changed. A successful `execute()` already makes the submitted values the baseline, so edits typed while the request ran stay marked as changes; do not rebase after saving. Call `setInitialValuesFromCurrentValues()` only to deliberately accept the current draft as the baseline.

## Validate without executing

```ts
const local = command.validateClientSide();   // generated rules and required properties, synchronous
const full = await command.validate();        // client rules, then the server's validation endpoint
```

Both return a command result; neither performs the command. Server validation is early feedback, not a permission check or a guarantee that execution will succeed.

A result describes the draft it was sent for. When you show validation yourself:

- Keep a revision counter. Bump it on every edit and when saving starts, and apply a `validate()` result only while its revision is still current.
- On blur, replace that field's messages with `result.validationResults.filter(r => r.members.includes(field))`, even when the list is empty, so a fixed field clears. `CommandResult` has no `hasErrors` or `getErrorsFor`.
- To save, always call `execute()`, even after a passing `validate()`: it checks the client rules again and the server decides. Take the status and messages from its result (`isSuccess`, `validationResults`), and disable the inputs and the button while it runs so the result matches the draft on screen.

## Read next

- [`typescript-commands-scope.md`](typescript-commands-scope.md) — read when aggregating a section with CommandScope or executing commands outside React.
