<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/csharp.md -->
# Review defaults in C#

What the .NET Chronicle client and the C# Arc backend do when the code says nothing. Check these before reporting a finding that depends on a default.

## First-append check

- The default strategy is optimistic, and it does not check the first append into a scope. `ChronicleOptions.ConcurrencyOptions.CheckFirstAppendIntoAScope` is `false` unless the application sets it.
- One append opts in with `ExpectingNoMatchingEvent()` on its concurrency scope builder.
- Finding: a command that opens a new event source or stream and decides something, with neither of these set.

## Default ids

| Artifact | Stored id when none is given | A rename or namespace move |
| --- | --- | --- |
| Event type, `[EventType]` | The type name | Changes the id on a rename only |
| Reactor, `[Reactor]` | The fully qualified type name | Changes the id either way |
| Reducer, projection | The fully qualified type name | Changes the id either way |

An explicit id, such as `[EventType("attendee-registered")]` or `[Reactor("welcome-email")]`, never changes. Compare declared ids with `cratis chronicle event-types list` and `cratis chronicle observers list`.

## Identity drift check

Before registering, the client compares declared artifacts with the store and reports likely drift, such as a renamed event type or reactor. `ChronicleOptions.ArtifactIdentityDrift` selects the policy:

- `Warn` (the default) logs findings and registers anyway.
- `Fail` refuses to register on a warning-level finding, which covers event types and reactors. Reducer and projection findings are information-level and never stop registration. Use it to gate CI or staging.
- `Ignore` skips the check.

It is a heuristic: findings are prompts, and it can miss a rename.

## Decision reads

With Arc and Chronicle, Arc read protection guards a command's eligible read-model reads at commit, with no code in the handler.

- **Mode.** `On` is the default. The project property `CratisReadProtection` sets `On`, `Measure` or `Off` for the project, and `[ReadProtection(ReadProtectionMode.On)]` sets it for one command. `Measure` only observes, and `Off` leaves plain read-model parameters unguarded.
- **Runtime cap.** The configuration key `Cratis:Arc:ReadProtection:MaximumMode` can only lower the mode: `Measure` turns `On` into `Measure`, and `Off` turns both into `Off`. Lowering removes the guard from plain read-model parameters only. A lowered command logs a startup warning. Read the deployed configuration, not only the code.
- **Advisory reads.** `[Unprotected]` on a command disables protection for it. On a read-model type or a parameter it makes that read advisory. On a method it covers only the reads in that method's body.
- **`[ProtectedDecision]`** opts a command into protected decision reads in every mode. Its `DecisionRead<T>` reads stay guarded under `Measure` and `Off`, whether declared or reached through the cap.

Report an unguarded read only after checking the mode in effect, the cap and these markers. A read that guards the right key and the events that change the decision is not a defect because it uses a read model. Declaring guards is covered by `cratis-chronicle-protect-decision` (profile `cratis/application`).
