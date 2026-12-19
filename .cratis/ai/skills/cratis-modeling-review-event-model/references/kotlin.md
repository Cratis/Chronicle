<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/kotlin.md -->
# Review defaults in Kotlin

What the Kotlin Chronicle client and Arc backend do when the code says nothing. Check these before reporting a finding that depends on a default.

## First-append check

- An append with no `concurrencyScope` in its `AppendOptions` uses `ConcurrencyScope.none`: nothing is checked, first append or later.
- An append through a declared event source with concurrency dimensions derives a guard from them, and an empty tail is checked as "no matching event".
- An explicit scope checks absence only when it is built with `withExpectsNoMatchingEvent()`.
- There is no client-wide default strategy or first-append switch.
- Finding: a deciding append with neither a derived nor an explicit scope.

## Default ids

| Artifact | Stored id when none is given |
| --- | --- |
| Event type, `@EventType` | The simple class name |
| Reactor, reducer, projection | The simple class name |

A class rename changes each of these; a package move does not. An explicit id never changes. Compare declared ids with `cratis chronicle event-types list` and `cratis chronicle observers list`.

## Identity drift check

This SDK has no check that compares declared artifacts with the store before registration. Compare the ids by hand with the store commands above.

## Decision reads

The Kotlin Arc backend does not guard a command's reads. A read is a guard only when the append carries a concurrency scope or a kernel constraint covers the rule (`cratis-chronicle-protect-decision` (profile `cratis/application`), `cratis-chronicle-constrain-append` (profile `cratis/application`)).
