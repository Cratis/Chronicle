<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-decision-reads.md -->
# Prove guarded reads and competing writes in C#

Applies when a command claims uniqueness, or decides from history that another writer could change before the commit.

## Prove a uniqueness claim

Exercise a real claim, then a conflicting one from a different source. This example uses decision mode. Seed the existing claim through `Given` so the constraint sees it in the shared log. For a legacy-mode scenario, seed the constraint's history through `EventScenario.Given` instead.

This fragment assumes the application registers a unique-name constraint over `CarrierRegistered.Name` and exposes its registered name as `CarrierConstraintNames.UniqueName`. Seeding an event does not register a constraint.

```csharp
public class when_registering_a_carrier_with_a_taken_name : Specification
{
    readonly EventSourceId _existing = EventSourceId.New();
    readonly EventSourceId _carrier = EventSourceId.New();
    readonly CommandScenario<RegisterCarrier> _scenario = new();
    CommandResult _result = null!;

    void Establish() => _scenario.Given.ForEventSource(_existing).Events(new CarrierRegistered("Aster"));
    async Task Because() => _result = await _scenario.Execute(new RegisterCarrier(_carrier, "Aster"));
    void Destroy() => _scenario.Dispose();

    [Fact] public void should_name_the_violated_constraint() => _result.ShouldHaveConstraintViolationFor(CarrierConstraintNames.UniqueName);
    [Fact] public async Task should_append_nothing_for_the_refused_carrier() => (await _scenario.EventLog.HasEventsFor(_carrier)).ShouldBeFalse();
}
```

`ShouldHaveConstraintViolationFor` checks both the `ConstraintViolation` reason and the exact name, so a missing read model or a different constraint cannot satisfy it. Keep the no-events fact: it verifies storage, which the result does not.

## Prove a guarded decision

A command whose read protection is `On` or `Measure` runs in decision mode automatically, and so does one with `[ProtectedDecision]`, a `DecisionRead<T>` parameter or a per-stream read model. Read protection is `On` unless the project or the command turns it off, so this is the usual mode; the exact rule is the mode table in [csharp-command-results.md](csharp-command-results.md). One shared log then supplies seeded history, the guarded read and the commit.

- Seed with `_scenario.Given.ForEventSource(id).Events(...)`. `_scenario.EventScenario` throws in this mode.
- Give the command state and assert the outcome. Do not invent sequence numbers or decision tokens, and do not simulate a concurrent writer: the guard itself is the framework's behavior, already covered there.
- Let Arc complete a protected command's unit of work: the command returns its events. Calling `Commit()` or `Rollback()` on that unit of work directly fails with `ProtectedUnitOfWorkRequiresOwner`. An aggregate root's own `Commit()` is narrower than it looks. Arc completes it as the owner only when read protection is on and the aggregate belongs to that command's own unit of work, not to a unit inherited from an outer command. Otherwise it is a direct completion, which fails the same way once protected reads have enrolled in the unit. A command executing as an occurrence effect refuses any early commit. Where the aggregate commit applies, read first and return that `Commit()` last; in every other case return the events.
- For an untyped `CommandScenario<object>`, call `EnableDecisionReads()` before seeding or executing. Typed scenarios select their initial store automatically; the same method can explicitly opt a legacy-mode typed scenario into the shared log.
- `AppendConcurrently(source, events)` (or `(source, route, events)`) queues competing events to append after the handler reads and before the commit. It is hidden from editor completion and exists to verify the framework's concurrency handling; use it only when the task explicitly asks to prove a guard against an interleaved writer, then assert `ShouldHaveValidationErrorBecauseOf(ValidationResultReason.ConcurrencyViolation)` and that nothing was appended. Queue it before the first `Execute`.

Setup errors in decision mode, all fixed in the spec:

| Thrown | Cause | Fix |
| --- | --- | --- |
| `EventScenarioUnavailableInDecisionMode` | `_scenario.EventScenario` was read in decision mode | Seed with `_scenario.Given`, assert with `_scenario.EventLog` |
| `DecisionReadsMustBeEnabledBeforeSeeding` | `EnableDecisionReads()` after events or a read model were seeded | Call it first |
| `DecisionReadsMustBeEnabledBeforeExecution` | `EnableDecisionReads()` after the first `Execute` or `Validate` | Call it first |
| `DecisionScenarioCannotOrderCustomExecutionScopes`, `ConcurrentAppendsCannotOrderCustomExecutionScopes` | A custom `ICommandExecutionScope` is registered in `_scenario.Services` | Remove it; prove that scope combination against a running host |
| `CompetingEventsMustBeQueuedBeforeExecution` | `AppendConcurrently` after the first `Execute` or `Validate` | Queue it in `Establish` |
| `DecisionScenarioRequiresTransactionalCommandScope`, `ConcurrentAppendsRequireTransactionalCommandScope` | The transactional command scope is missing from `_scenario.Services` | Keep the scenario's default registrations; do not remove or replace that scope |

One setup error is not thrown. The queued events are appended while the command completes, so when the store refuses one, `Execute` returns an unsuccessful `CommandResult` with the `CompetingEventCouldNotBeAppended` message in `ExceptionMessages`. Queue an event the store accepts; a spec that only asserts an unsuccessful result would pass for this wrong reason, so assert the concurrency reason as above.

To prove a concurrency rule on a direct append rather than a command, pass the real expected tail in the concurrency scope and assert `ShouldHaveConcurrencyViolations()` on the append result. `ConcurrencyScope.None` proves that no guard applies.

## Check that every guarded read is admitted

Chronicle refuses a guarded read of a model it cannot protect, and with read protection `On` that refusal stops the host at startup by default. One assembly-wide spec catches it before deployment without executing a command:

```csharp
using Cratis.Arc.Chronicle.Testing.Commands;

public class when_checking_decision_read_admission
{
    [Fact]
    public void should_admit_every_protected_decision_read() =>
        DecisionReadAdmissions.ShouldAdmitDecisionReadsIn(typeof(RegisterCarrier).Assembly);
}
```

A failure throws `DecisionReadsAreRefused` and lists each command, read model and refusal reason. `ShouldAdmitDecisionReadsOf(commandTypes)` checks named commands; `FindRefused(commandTypes)` returns the refusals (`CommandType`, `ReadModelType`, `Reason`) instead of throwing.

- The helper evaluates only the declared policy (command and assembly declarations). It ignores the runtime cap and the `StartupAdmissionCheck` setting, so an environment running with `Log` or `Off` cannot hide a refusal from this spec. Make this spec the CI gate, not host startup or a deployed smoke test.
- Projections compiled into the spec project take part in discovery. Never add a spec-local projection for a production read model to make admission pass: it can make that model ambiguous.

The helper cannot see an `IDecisionReads.Get<T>(key)` call inside a method body. Check that model directly, or run the command in a scenario:

```csharp
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Testing.Events;

using var store = new EventStoreForTesting();
var admission = store.GetDecisionReads().Admit<CarrierBalance>();
admission.IsAdmitted.ShouldBeTrue();
```

On refusal, `admission.Reason` names the `DecisionReadRefusalReason`. For a per-stream fold, check `AdmitForStream<T>()` instead.
