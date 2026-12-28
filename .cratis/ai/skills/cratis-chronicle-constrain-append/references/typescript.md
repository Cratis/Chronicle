<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/references/typescript.md -->
# Enforce append constraints in a Node server

## Reserve and release a field

Names are illustrative. Mark the public instance field, not the source ID. Import these event classes before store discovery:

```ts
import { field } from '@cratis/fundamentals';
import { eventType, unique, removeConstraint, ConstraintId } from '@cratis/chronicle/events';

@eventType()
export class CodeAssigned {
    @unique('PickupCode') @field(String) code = '';
}

@eventType()
@removeConstraint('PickupCode')
export class LockerEmptied {}
```

`@unique()` defaults to the property name on a field, class name on a class. Prefer a stable explicit name. `@unique('PickupCode', 'Code already assigned')` supplies a message; `@unique({ name: 'PickupCode', message: 'Code already assigned', eventSequences: ['event-log'] })` also restricts sequences. Repeat `@removeConstraint(name)` for each rule a lifecycle event releases; multiple event classes may remove the same rule.

Use normal client artifact discovery, or include all participants explicitly in the client's `IClientArtifactsProvider.eventTypes` and dedicated definitions in `constraints`. For example, given the application's other artifact arrays in `otherArtifacts`:

```ts
import { ChronicleClient, ChronicleOptions } from '@cratis/chronicle';

const client = new ChronicleClient(ChronicleOptions.fromConnectionString(connectionString, {
    discoveryPatterns: [],
    clientArtifactsProvider: { ...otherArtifacts, eventTypes: [CodeAssigned, LockerEmptied], constraints: [] }
}));
const store = await client.getEventStore('Lockers');
if (!store.constraints.hasFor(new ConstraintId('PickupCode'))) throw new Error('Missing PickupCode');
```

`hasFor` checks the locally discovered registered name, not the index. In a custom registration lifecycle, `await store.constraints.discover()` compiles the provider's declarations; `await store.constraints.register()` sends them. Exercise the rule on the kernel in a fresh test namespace:

```ts
const claim = (source: string) => store.eventLog.append(source, Object.assign(new CodeAssigned(), { code: 'P7' }));
const first = await claim('locker-a');
const second = await claim('locker-b');
if (!first.isSuccess || second.isSuccess || !second.constraintViolations.some(v => v.constraintId === 'PickupCode')) {
    throw new Error('Expected only the first locker to claim P7');
}
const released = await store.eventLog.append('locker-a', new LockerEmptied());
if (!released.isSuccess || !(await claim('locker-b')).isSuccess) throw new Error('Release failed');
```

The owner may reclaim its current key; a new key replaces the old one. Matching is case-sensitive by default. A violation carries `constraintId`, `message` and string-valued `details`; branch on the ID, not prose. Do not log raw details indiscriminately. Inspect `errors` and `concurrencyViolation` separately. `waitForCompletion()` is not an append-success check.

## Composite keys, comparison and scope

Use **one** dedicated definition instead of field decorators for this variant. The claiming event classes below provide the indicated string fields; register both, both removers and the definition. Within one depot, the tuple `(zone, code)` must be free for this kind of source and stream:

```ts
import { constraint, type IConstraint, type IConstraintBuilder } from '@cratis/chronicle/events';

@constraint('DepotPickupCode')
export class DepotPickupCode implements IConstraint {
    define(b: IConstraintBuilder): void {
        b.perEventSourceType().perEventStreamType().perEventStreamId().forEventLog()
            .unique(u => u.on(DepotCodeAssigned, e => e.zone, e => e.code)
                .on(DepotCodeChanged, e => e.zone, e => e.newCode)
                .ignoreCasing().removedWith(LockerEmptied).removedWith(LockerRetired)
                .withMessage('Pickup code already assigned'));
    }
}
```

Keep property order consistent across `on` calls; multiple same-name field decorators on different fields of **one** event do not build a tuple. Select only the scope dimensions required; all three are off by default. Use `forEventSequences('dispatch', 'returns')` for named sequences (strings or `EventSequenceId`); no selection means all sequences independently. Merged selections form a union unless any declaration is unrestricted. Do not merge decorators into a scoped or case-insensitive fluent rule: decorator scopes and comparison must match.

`@constraint()` uses the definition class name if no ID is supplied. `u.withName('Alias')` sets the inner capture name but does **not** change the registered property-rule ID: name the outer decorator instead. `withMessageFrom(() => configuredMessage)` evaluates at definition time, with no violation argument. A static or computed template can contain `{key}` for matching `details` entries; the client substitutes them when resolving the append result (`Constraints.resolveMessageFor` on the concrete manager).

## Once per lifecycle

Apply `@unique('DispatchDecision')` to each of the **classes** `DispatchApproved` and `DispatchDeclined`, and `@removeConstraint('DispatchDecision')` to `DispatchReset`. Register all three event types. Either decision then excludes both alternatives for the same source until reset. For just one occurrence type, omit the second declaration.

For custom scope use `b.perEventStreamId().uniqueFor(DispatchApproved, 'Already decided', 'DispatchDecision')`. For an alternative, make a **separate** definition with a distinct `@constraint` ID, the same scope and `uniqueFor(DispatchDeclined, 'Already decided', 'DispatchDecision')`. Repeating `uniqueFor` on one builder replaces the captured type, rather than grouping it. The named reset decorator works for fluent occurrence rules too.

Event-driven closure: put `@closesStream({ dimensions, eventStreamIdFrom, reopenedBy, name })` on the closing event class. A kernel that cannot enforce it fails registration with `ClosesStreamConstraintsNotSupported`.

## Not supported in this SDK

- A preflight lookup is not a reservation; rely on the constraint, not a read-then-append check.
- To keep several values per owner, call `withMode(UniqueConstraintMode.PerValue)` on the unique-constraint builder. Each value stays claimed until a removal event releases it: `removedWith(Event, e => e.value)` names the value to release, and without accessors the event releases every value its event source holds. The default `PerEventSource` keeps one value and a new claim releases the previous one; there a removal event releases the claim whatever value it names. `EventScenario` rejects `PerValue` rules, so prove those against a kernel.
- Typed violation kind, offending event type and sequence number on `ConstraintViolation`, typed unavailable-index/retry metadata, and per-violation provider callbacks: map known IDs in the application; use structured details when present. Do not infer a collision or retryability from arbitrary `errors[].message`. After a confirmed index refusal, retry the unchanged append with backoff, not an ambiguous write.
- Application-level reindex request: use the authenticated operator `POST /api/events/constraints/operator/reindex-constraints`, e.g. `{"eventStore":"Lockers","namespace":"default","eventSequenceId":"event-log","constraintNames":["PickupCode"]}`. Empty names select all applicable indexes. Check command errors, follow the job ID in `response` to successful completion in Workbench, then re-test contention.
