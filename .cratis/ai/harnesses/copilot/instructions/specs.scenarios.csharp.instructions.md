---
applyTo: "**/for_*/**/*.cs, **/when_*/**/*.cs"
paths:
  - "**/for_*/**/*.cs"
  - "**/when_*/**/*.cs"
profile: application
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.scenarios.csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# C# scenario specs

- Assert validation-only behavior on the result returned by `Validate(command)`; it does not update `LastResult`, so that property can still describe an earlier execution.
- Use `Execute(command)` to prove a submitted command is refused. Assert the kind on its result (`ShouldBeRejected()`, `ShouldBeDenied()` or `ShouldHaveConstraintViolationFor(name)`) and await `ShouldNotHaveAppendedEvents()` on the scenario, which checks the last execution. `ShouldNotBeSuccessful()` alone also passes on exceptions or missing dependencies.
- Match validation results with `ShouldContain(predicate)` on stable metadata: `Reason`, `Members` and `ReasonDetail` when populated. Human-facing messages can change.
- Seed every read model a validator, `Provide()` or `Handle()` reads; otherwise the command is rejected as `DependencyUnavailable` before any rule runs. Assert that reason only when it is the behavior.
- Register the caller's identity for a command with authorization: authorization runs before validation, so an anonymous `Validate()` never reaches the rule the case names.
- Prove a constraint with `EventScenario` history at the append boundary; a seeded read model cannot prove append-time uniqueness.
- Cover each event, key, join, child collection and removal a projection declares. Drive two children with distinct keys: without an explicit key children are identified by event source, so one child passes with a wrong key.
- Event sequence numbers start at 0: after one append the tail is 0.

Scenario APIs: `cratis-specifications-exercise-backend`.
