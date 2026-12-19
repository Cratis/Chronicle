<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-commands-scope.md -->
# CommandScope and commands outside React in TypeScript


## Aggregate a section with CommandScope

```tsx
import { useState } from 'react';
import { CommandScope, useCommandScope } from '@cratis/arc.react/commands';

import { RenameVisit } from './proxies';

type Draft = NonNullable<Parameters<typeof RenameVisit.use>[0]>;

function Editors({ initial }: { initial: Draft }) {
    const scope = useCommandScope();
    const [command, setDraft] = RenameVisit.use(initial);
    const [status, setStatus] = useState('');
    const disabled = !scope.hasChanges || scope.isPerforming;

    async function save() {
        try {
            const result = await scope.execute();
            setStatus(result.isSuccess ? 'Saved.' : 'Not all changes were saved.');
        } catch {
            setStatus('Save interrupted. Check which changes were saved before retrying.');
        }
    }

    function discard() {
        scope.revertChanges();
        setDraft({ visitId: command.visitId, title: command.title });
        setStatus('');
    }

    return <>
        <input aria-label="Title" value={command.title ?? ''}
            onChange={event => setDraft({ visitId: command.visitId, title: event.target.value })} />
        <button disabled={disabled} onClick={save}>Save all</button>
        <button disabled={disabled} onClick={discard}>Discard</button>
        <p role="status">{status}</p>
    </>;
}

export function VisitEditor({ initial }: { initial: Draft }) {
    return <CommandScope><Editors key={String(initial.visitId)} initial={initial} /></CommandScope>;
}
```

For one Save/Discard bar, register all editors in the same nearest scope. Dirty tracking, sequential execution and discard cover only its directly registered commands. Only aggregated failures and exceptions include child scopes; coordinate separate scopes explicitly if they must save together. After reverting, pass each editor’s restored values through its setter to refresh its inputs.

`scope.execute()` runs only the commands that have changes and returns their combined result: `isSuccess`, `isValid` and `isAuthorized` are true only when they are true for every executed command, and `validationResults` and `exceptionMessages` hold the findings of all of them. For a summary that stays on screen after the call, read the scope instead: `hasValidationFailures` with `aggregatedValidationFailures`, and `hasExceptions` with `aggregatedExceptions`.

Use `setHasChanges` and `setIsPerforming` on the scope if its parent needs dirty and busy indicators. `onSuccess` signals one command’s success, not a successful batch. A later failure does not undo earlier saves.

## Outside React

```ts
const command = new ScheduleVisit();
command.siteId = siteId;
command.scheduledFor = date;
const result = await command.execute();
```

A constructed command uses the process-wide configuration, which the host writes when it mounts (service, API prefix, origin and headers callback); it does not register with a scope and does not get the host's `locale`. Prefer the hook inside components; the exception is one instance per gesture when gestures can overlap (see [instant feedback](typescript-instant-feedback.md)).

`execute()` does not throw on a network failure or an unreadable response: it returns a result with `hasExceptions` true and `isRetryable` false, so handle those by branching on the result flags. The server may already have run the command in that case; resend only a command that is safe to repeat. The call can still reject on an unexpected error, such as a headers callback that throws, so keep a `catch` for that, as in the React example above.

- Busy state without React: `getCommandExecutionState(command).isExecuting` reads it, and `subscribeToCommandExecutionState(command, onChange)` calls `onChange` when the first execution starts and when the last one settles; it returns the function that unsubscribes. Both come from `@cratis/arc/commands`.
- `command.onPropertyChanged(property => ..., this)` notifies when a command property is assigned, for code that must react to edits without React state.
- `IdentityProvider` from `@cratis/arc/identity` is the non-React identity access; see Outside React in [AuthProxy, identity outside React and availability](typescript-identity-proxy.md).
