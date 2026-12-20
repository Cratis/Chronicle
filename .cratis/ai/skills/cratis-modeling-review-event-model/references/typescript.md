<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/typescript.md -->
# Review defaults in TypeScript

What the TypeScript Chronicle client and Arc backend do when the code says nothing. Check these before reporting a finding that depends on a default.

## First-append check

- `ChronicleOptions.concurrencyScopeStrategy` defaults to `ConcurrencyScopeStrategies.optimistic`; `none` disables derived guards.
- The optimistic strategy derives a guard only for an append through a registered route that declares concurrency dimensions. It then treats an empty tail as "no matching event", so that first append is checked.
- An append with no such dimensions has no derived guard at all. There is no separate first-append switch.
- Finding: a deciding append that has neither concurrency dimensions on its route nor an explicit scope.

## Default ids

| Artifact | Stored id when none is given |
| --- | --- |
| Event type, `@eventType()` | The class name |
| Reactor, reducer, projection | The class name |

A class rename changes each of these; moving the file does not. A build step that renames classes changes them too, so a minified server bundle needs explicit ids such as `@eventType('attendee-registered')`. Compare declared ids with `cratis chronicle event-types list` and `cratis chronicle observers list`.

## Identity drift check

This SDK has no check that compares declared artifacts with the store before registration. Compare the ids by hand with the store commands above.

## Decision reads

The TypeScript Arc backend does not guard a command's reads. A read is a guard only when the append carries a concurrency scope or a kernel constraint covers the rule (`cratis-chronicle-protect-decision` (profile `cratis/application`), `cratis-chronicle-constrain-append` (profile `cratis/application`)).
