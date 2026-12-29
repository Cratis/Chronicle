<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/elixir.md -->
# Review defaults in Elixir

What the Elixir Chronicle client and Arc backend do when the code says nothing. Check these before reporting a finding that depends on a default.

## First-append check

- The client's `concurrency:` option defaults to `[default: :none, check_first_append: false]`: an append without an explicit scope is unchecked.
- `default: :optimistic` guards routed appends from the tail, and still skips an empty history unless `check_first_append: true` is also set.
- An explicit scope on one append wins over both.
- Finding: a deciding append with the strategy left at `:none` and no explicit scope, or a first append that decides with `check_first_append` unset.

## Default ids

| Artifact | Stored id when none is given |
| --- | --- |
| Reactor, reducer, projection | The full module name |

A module rename or move changes a derived id (full module path for reactors, reducers and projections; last segment for event types and read models). `mix chronicle.ids --otp-app my_app` lists each id and whether it is pinned; treat an unpinned observer id as a lead. Compare declared ids with `cratis chronicle event-types list` and `cratis chronicle observers list`.

## Identity drift check

Before registering, the client compares declared artifacts with the store. The `:drift_policy` client option selects the policy:

- `:warn` (the default) logs findings and registers anyway.
- `:fail` refuses to register on a warning-level finding: an event type generation whose schema changed without a new generation, or an observer whose handled event types changed. Use it to gate CI or staging.
- `:ignore` skips the check.

An observer the store has but the code no longer declares is information only and never stops registration, because another client of the same store may own it. Only observers on the event log are compared. The schema comparison is by property names, nesting and type category, so findings are prompts.

## Decision reads

The Elixir Arc backend does not guard a command's reads. A read is a guard only when the append carries a concurrency scope or a kernel constraint covers the rule (`cratis-chronicle-protect-decision` (profile `cratis/application`), `cratis-chronicle-constrain-append` (profile `cratis/application`)).
