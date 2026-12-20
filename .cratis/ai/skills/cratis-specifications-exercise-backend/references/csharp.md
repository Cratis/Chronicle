<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp.md -->
# Exercise a C# backend

## Contents

- Setup
- What to prove per slice type
- What a scenario does not prove
- Default path: refuse an invalid command
- Common mistakes
- Command scenario
- Command result assertions
- Appended events
- Seeding before the act
- Slice
- Decision and validator checks without the pipeline
- Authorization check and wiring check
- Query scenario
- Event scenario
- Read-model scenario
- Reactor scenario
- Occurrence scenario
- Graph scenario and graph substitutes
- Running kernel and HTTP host
- Relational storage
- Not supported in this SDK

Names in the examples are illustrative; the application's own domain language replaces them.

## Setup

| Package | Brings |
| --- | --- |
| `Cratis.Arc.Testing` | `CommandScenario<TCommand>`, `QueryScenario<TReadModel>`, `CommandAuthorization`, `CommandWiring`, command-result, decision and validator assertions |
| `Cratis.Arc.Chronicle.Testing` | Event seeding and appended-event assertions on command and query scenarios, `Slice<TCommand>`, `ChronicleCommandWiring`, `DecisionReadAdmissions`; brings the two other testing packages |
| `Cratis.Chronicle.Testing` | `EventScenario`, `ReadModelScenario<TReadModel>`, `ReactorScenario<TReactor>`, `OccurrenceScenario<THandler>`, `GraphScenario`, `ProjectionSlice<TReadModel>`, `ReactionSlice<TReactor>` |
| `Cratis.Testing` | Meta package with the Arc and Chronicle testing packages |
| `Cratis.Arc.Neo4j.Testing`, `Cratis.Arc.Neo4j.Chronicle.Testing` | Graph-session and graph substitutes |
| `Cratis.Chronicle.XUnit.Integration.v3` | Running-kernel fixtures for xUnit |

Write specs with `Cratis.Specifications` and the runner package the repository already uses (for xUnit, `Cratis.Specifications.XUnit.v3`): `Establish`, `Because`, `Destroy` and `should_` facts.

Versions:

- Match `Cratis.Chronicle.Testing` to the application's Chronicle client release, and use Arc testing packages compatible with the application's Arc packages.
- Arc and Chronicle have independent release numbers. Do not make the numbers equal; the Arc dependency that `Cratis.Chronicle.Testing` release declares is the minimum, and the application's Arc release must be that version or a compatible newer one. With the `Cratis` meta package, check its dependencies the same way.
- `Cratis.Chronicle.Testing` brings `Cratis.Arc` and `Cratis.Arc.Core`, so a Chronicle-only spec project needs no Arc reference.
- To move Arc to a compatible newer release, pin `Cratis.Arc` and `Cratis.Arc.Core` to one version in `Directory.Packages.props` and reference both in the spec project, or enable `CentralPackageTransitivePinningEnabled` there. Align the other Arc runtime packages with it, never go below the versions the testing package declares, and rerun the scenarios.

Where the specs live: a separate spec project by default. When the application project already compiles its specs beside its slices, follow [csharp-colocated.md](csharp-colocated.md).

### When the application host references the testing package

This happens when specs are compiled into the application project.

- Register the Chronicle client as usual; the order relative to Arc does not matter. In a host that only runs the client, kernel commands and queries stay out of the application's Arc endpoints, and the application's own commands, queries and authorization policies are unchanged. A container that also hosts the kernel, such as the in-process silo of the xUnit fixtures, keeps them: the kernel dispatches its own work through Arc.
- Register a custom `ICommandHandlerProvider` or `IQueryPerformerProvider` as an individual implementation. Do not replace the `IInstancesOf<ICommandHandlerProvider>` or `IInstancesOf<IQueryPerformerProvider>` collection: that is refused at client registration when the replacement is already present, or at host startup when it is added afterwards.

## What to prove per slice type

Each row lists the proofs a slice of that type needs; follow the link for how to write them.

| Slice type | Prove | Read |
| --- | --- | --- |
| State Change | Each decision branch: call `Handle()` directly when the decision can be invoked without the pipeline, otherwise go through `CommandScenario`. The accepted outcome through `CommandScenario`, with the exact appended event and its event source. One case per refusal, asserting its kind; for a refusal before commit, also that nothing was appended. | [csharp-command-results.md](csharp-command-results.md) |
| State View | The read model through `ReadModelScenario` for each event, key, join, child collection and removal. The query through `QueryScenario` when it filters, pages or authorizes; a query restricted to a named authentication scheme fails closed there, so prove that one in an HTTP-hosted spec. | [csharp-read-models.md](csharp-read-models.md), [csharp-query-scenario.md](csharp-query-scenario.md) |
| Automation | A reactor that returns its events or commands: `ReactorScenario`, asserting what it produced, and the same event delivered twice. With its default recording handlers the scenario records what the reactor returned and does not execute it, so prove the outside effect separately. Explicit side-effect handlers passed to the constructor replace the recorder and may execute what the reactor returns; assert against those handlers then. A reactor that executes commands through an injected `ICommandPipeline`: call the handler with a substituted pipeline; assert the commands issued, and for each kind of unsuccessful result whether the handler throws or tolerates it, as its code decides. | [csharp-reactors.md](csharp-reactors.md) |
| Translation | Call the handler directly: filtered input issues nothing, accepted input maps field by field, and each kind of unsuccessful result throws or is tolerated as the handler's code decides. Add specs against a running kernel for the two repeats, which are different cases: the same input arriving again through the real adapter, and Chronicle retrying an event whose command succeeded before the reactor acknowledged it. Without them, report delivery and the outside system as unproven. | [csharp-reactors.md](csharp-reactors.md), [csharp-integration.md](csharp-integration.md) |
| Screen | Each decision the screen makes. | `cratis-specifications-test-application-ui` (where installed) |

A reactor that calls the command pipeline is not failed by an unsuccessful result unless its own code throws on it, so which results it throws on and which it tolerates is behaviour to prove.

## What a scenario does not prove

Every scenario here runs in process. None of them proves observer delivery, storage in a real sink, transport or HTTP: those need a running kernel or the HTTP host ([csharp-integration.md](csharp-integration.md)). Beyond that, each scenario has its own limit and one combination to avoid.

| Scenario | It does not prove | Do not combine |
| --- | --- | --- |
| `CommandScenario` | That a query or subscription sees what the command appended. That needs a query scenario sharing its services and context: [csharp-query-scenario.md](csharp-query-scenario.md). | One fact seeded through both `Given` and `EventScenario.Given`, or `EventScenario` at all in decision mode, where it throws. Decide the mode first: [csharp-command-results.md](csharp-command-results.md). |
| `QueryScenario` | Anything about a command scenario created independently: the two have separate state, so waiting for the next emission times out. A query whose method calls `IReadModels.GetInstances<T>()`: the result fails with a message containing "not available in test scenarios", whatever was seeded. Prove that query against a running kernel. | The same event seeded through both `commands.Given` and `queries.Given` once the scenarios are shared: they write to one seed store and the observation folds both copies. Seed each event once. |
| `EventScenario` | That a projection, reducer or reactor was delivered the event by an observer. `ReadModels` folds the scenario's own log on each read. | Appends through `Defaults.Instance.EventStore` or another store: that is a different log, which this scenario's `ReadModels` never reads. |
| `ReadModelScenario` | Collection reads and subscriptions. It collects its input instead of appending it to a log, so its `ReadModels` serves only `GetInstanceById` for seeded instances. | `ReadModels.GetInstances` or `ReadModels.Observe` expecting the scenario's output: `Observe` throws `ReadModelCannotBeObserved` and `GetInstances` needs a running Chronicle. Assert through `Instance`, `Instances` or `InstanceForEventSourceId`. Hand code that enumerates or observes through `IReadModels` the `ReadModels` of an `EventScenario` instead ([csharp-events.md](csharp-events.md)). |
| `ReactorScenario` | That anything was sent, appended or executed. The default recorder records what the reactor returned; it does not append events, execute commands or call a registered `IReactorSideEffectHandler`. | An assertion on a gateway or a substitute behind a side-effect handler after a default-recorder run: it was never called. Assert `Produced` or `ShouldHaveProduced<T>`, and prove the effect in a spec of the handler or against a running kernel. |

A reactor that returns a custom type still needs an `IReactorSideEffectHandler` claiming that type registered in `scenario.Services`; without one, the scenario throws `InvalidReactorHandlerReturnType`. The registration only makes the return type legal: the recorder keeps the value and the handler does not handle it.

### Members each scenario has

Use only these. A member a neighbouring scenario has is not implied here: writing it is a compile error, not a setup error.

| Scenario | Arrange and act | Read and assert | It has no |
| --- | --- | --- | --- |
| `CommandScenario<TCommand>` | `Given`, `WithClaims`, `WithPrincipal`, `Unauthenticated`, `Tenant`, `Clock`, `PinGeneratedValue`, `Services`, `Execute`, `Validate` | The returned `CommandResult`, `LastResult`, `AppendedEvents`, `EventLog`, `ShouldHaveAppendedEvent...`, `ShouldNotHaveAppendedEvents` | `When`, `ReadModels`, `Perform` |
| `QueryScenario<TReadModel>` | `Given`, `Services`, `Perform`, `Observe` | The returned `QueryResult`; `Initial` and `Next()` on the observation | `When`, `ReadModels`, `EventLog`, `Execute`, `WithClaims`, `WithPrincipal`, `Unauthenticated` |
| `EventScenario` | `Given`, `When`, `Time` | Append results, `EventLog`, `ReadModels` | `Services`, `Instance`, `Instances` |
| `ReadModelScenario<TReadModel>` | `Given`, `ProcessEventsFor`, `ProcessAppendedEvents`, `Services`, `Substitutions` | `Instance`, `Instances`, `InstanceForEventSourceId`, `InstanceForKey`, `Should...ReadModel` | `When`, `EventLog`, a working `ReadModels.GetInstances` or `ReadModels.Observe` |
| `ReactorScenario<TReactor>` | `Given`, `Redeliver`, `Services` | `Produced`, `ProducedEvents`, `PartitionOutcomes`, `ShouldHaveProduced...`, `ShouldHaveDeferred`, `ShouldHaveFailed` | `When`, `EventLog`, `AppendedEvents`, `Instance` |

`IReadModels` in process, by where it comes from:

| Source of `IReadModels` | `GetInstanceById` | `GetInstances` | `Observe` |
| --- | --- | --- | --- |
| `EventScenario.ReadModels` | Folded from the scenario's log | Folded from the scenario's log | Emits the initial collection, then emits changed results after successful append batches |
| `ReadModelScenario.ReadModels` | Only an instance pinned with `.ReadModel(...)`; `null` for a source that has only events | Throws `GrainNotAvailableInTestScenario` | Throws `ReadModelCannotBeObserved` |
| Injected into a query run by `QueryScenario` | Folded from the seeds | The query result fails | Emits the folded collection |

So the default for code that takes `IReadModels` and enumerates or observes it is an `EventScenario`: append the history with its `Given` and pass its `ReadModels`. Never substitute `IReadModels` by hand to prove such code: a substitute returns what the spec told it and exercises no fold.

## Default path: refuse an invalid command

Seed another registration so earlier history is distinguishable from this command’s work.

```csharp
using System.Linq;
using System.Threading.Tasks;
using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Arc.Validation;
using Cratis.Specifications;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Events;
using FluentValidation;
using Xunit;

namespace Shipping.Specs.for_RegisterCarrier;

[EventType]
public record CarrierRegistered(string Name);

[Command]
public record RegisterCarrier(EventSourceId Id, string Name)
{
    public CarrierRegistered Handle() => new(Name);
}

public class RegisterCarrierValidator : CommandValidator<RegisterCarrier>
{
    public RegisterCarrierValidator() => RuleFor(c => c.Name).NotEmpty().WithState(_ => "name-required");
}

public class when_submitting_an_empty_name : Specification
{
    readonly CommandScenario<RegisterCarrier> _scenario = new();
    CommandResult _result = null!;

    void Establish() => _scenario.Given.ForEventSource(EventSourceId.New()).Events(new CarrierRegistered("Aster"));
    async Task Because() => _result = await _scenario.Execute(new RegisterCarrier(EventSourceId.New(), ""));
    void Destroy() => _scenario.Dispose();

    [Fact] void should_be_authorized() => _result.ShouldBeAuthorized();
    [Fact] void should_refuse_the_command() => _result.ShouldNotBeSuccessful();
    [Fact] void should_report_the_name_rule() => _result.ValidationResults.ShouldContain(
        rule => rule.Reason == ValidationResultReason.Rule && rule.Members.Contains("name") && rule.State is "name-required");
    [Fact] Task should_not_append_an_event() => _scenario.ShouldNotHaveAppendedEvents();
}
```

The stable `State` distinguishes the required-name rule from other rules on the same member without coupling the spec to the validation message. To prove `should_report_the_name_rule` can fail, remove only the required-name rule: that fact must turn red; then restore it.

For the accepted case, when the handler decides something, assert `_result.ShouldBeSuccessful()` and `await _scenario.ShouldHaveAppendedEvent<RegisterCarrier, CarrierRegistered>(id, e => e.Name == "Aster")`.

Await every assertion that returns `Task`. Chronicle's analyzer reports a Cratis `Should...` assertion whose returned task is discarded as error `CHR0039`: its failure may be carried on a task nobody observes, so the spec could pass regardless of behaviour. Some of these assertions happen to throw before returning; await them all the same. A failed assertion throws its own exception type whose message states what was expected: `CommandResultAssertionException`, `CommandAuthorizationAssertionFailed`, `AppendResultAssertionException`, `EventSequenceAssertionException`, `ReadModelAssertionFailed`, `ReactorSideEffectAssertionException`, `BatchPartitionOutcomeAssertionException` or `OccurrenceScenarioAssertionFailed`. Let it fail the spec, never catch it.

## Common mistakes

- Preserve existing placement and any `#if DEBUG` guards when extending co-located specs; a new case does not need a new project. See [csharp-colocated.md](csharp-colocated.md).
- An unauthorized caller never proves a validation rule. Give that case the required role; exercise denial separately.
- Command and query Chronicle givens are synchronous; read-model scenario event givens return a task.

## Command scenario

`CommandScenario<TCommand>` (namespace `Cratis.Arc.Testing.Commands`): `Services`, `Execute(command)`, `Validate(command)`, `LastResult`, `Operations`, `Context`, `WithPrincipal`, `WithClaims`, `Unauthenticated`, `Tenant`, `Clock`, `PinGeneratedValue`, `AllowGeneration`, `GeneratedValues`. Details and false greens: [csharp-command-results.md](csharp-command-results.md).

The scenario's service provider is local to the scenario: it never replaces the process-wide provider an Arc host sets. Code that reads that process-wide provider directly, such as the MongoDB and EF Core `Observe()` query extensions, therefore does not see `scenario.Services`; it uses the running host's provider, or throws `ServiceProviderNotConfigured` when no host has set one. Prove such code through the HTTP host ([csharp-integration.md](csharp-integration.md)).

## Command result assertions

`ShouldBeSuccessful`, `ShouldNotBeSuccessful`, `ShouldBeValid`, `ShouldHaveValidationErrors`, `ShouldHaveValidationErrorFor(message)`, `ShouldHaveValidationErrorBecauseOf(reason)`, `ShouldHaveConstraintViolationFor(name)`, `ShouldBeRejected([reason])` (a concurrency conflict is `ShouldHaveValidationErrorBecauseOf(ValidationResultReason.ConcurrencyViolation)`), `ShouldBeAuthorized`, `ShouldNotBeAuthorized`, `ShouldBeDenied`, `ShouldHaveExceptions`, `ShouldNotHaveExceptions`, and the operation assertions `ShouldHaveExecutedOperation<T>`, `ShouldHaveCompensatedOperation<T>`, `ShouldHaveNoOperationInvocations`. See [csharp-command-results.md](csharp-command-results.md).

## Appended events

Awaited assertions on the scenario: `ShouldHaveAppendedEvent<TCommand, TEvent>(id[, predicate])`, `ShouldHaveAppendedEventsInOrder`, `ShouldHaveAppendedEventsInAnyOrder`, `ShouldNotHaveAppendedEvents([id])`, `ShouldHaveTailSequenceNumber`, `ShouldHaveCompletedStream`. Raw records: `AppendedEvents`, `CompletedStreams`. See [csharp-command-results.md](csharp-command-results.md).

## Seeding before the act

`Given.ForEventSource(id)[.OnRoute(route)].Events(...)` and `.ReadModel(instance)`; `EventRoutes` resolves a route; the scenario runs in decision mode unless the command's read protection is `Off` and it declares no decision dependency: `Given` then seeds one shared log, routed seeds work and `EventScenario` throws. In legacy mode `Given` seeds injected read models only and `EventScenario.Given` seeds the log that constraints see. The mode table is in [csharp-command-results.md](csharp-command-results.md). Guarded reads, uniqueness, competing writers (`AppendConcurrently`) and `DecisionReadAdmissions`: [csharp-decision-reads.md](csharp-decision-reads.md).

## Slice

`Slice<TCommand>`: given events, read models and caller, `Run()`, then assertions on `Then`. See [csharp-slice.md](csharp-slice.md).

## Decision and validator checks without the pipeline

`ShouldBeEvent`, `ShouldContainEvent`, `ShouldTarget` on a returned decision; `ShouldBeAccepted`, `ShouldBeRejected` on a `Result<T, ValidationResult>`; `ShouldAccept`, `ShouldReject` on a validator. See [csharp-slice.md](csharp-slice.md).

## Authorization check and wiring check

`CommandAuthorization.For<TCommand>`, `CommandWiring.ShouldBeExecutableIn`, `ChronicleCommandWiring`. See [csharp-command-results.md](csharp-command-results.md).

## Query scenario

`QueryScenario<TReadModel>`: `Perform`, `Observe`, `Given.ForEventSource(id).Events(...)` / `.ReadModel(...)`. See [csharp-query-scenario.md](csharp-query-scenario.md).

## Event scenario

`EventScenario`: `Given`, `When`, append-result and event-log assertions, closing and reopening scopes, redaction (and what needs a kernel: revising, observer replay), `Time`, `Defaults`. See [csharp-events.md](csharp-events.md).

## Read-model scenario

`ReadModelScenario<TReadModel>` (seeding, keyed reads, match assertions, strictness, `Substitutions`) and `ProjectionSlice<TReadModel>`. See [csharp-read-models.md](csharp-read-models.md).

## Reactor scenario

`ReactorScenario<TReactor>` (events, route filters and `OnStream`, read models, history and `Redeliver`, `Page` batches, produced-event assertions) and `ReactionSlice<TReactor>`. See [csharp-reactors.md](csharp-reactors.md).

## Occurrence scenario

`OccurrenceScenario<THandler>` and `OccurrenceContextBuilder`. See [csharp-reactors.md](csharp-reactors.md).

## Graph scenario and graph substitutes

`GraphScenario`, `UseGraphSubstitute`, `UseGraphSessionSubstitute`. See [csharp-graphs.md](csharp-graphs.md).

## Running kernel and HTTP host

Fixtures, artifact overrides, completion and observer waits, collected appends and `HttpClient` helpers. See [csharp-integration.md](csharp-integration.md).

To prove delivery of a projection in a running store: check the append result, await `WaitForCompletion()` on it (namespace `Cratis.Chronicle.Observation`), require `IsSuccess` and no `TimedOut` on what it returns, then query the stored row by the same ID. When a query also filters by caller, check the returned IDs as that caller; the stored row alone cannot prove visibility.

## Relational storage

Specs over an Entity Framework Core context: [csharp-relational.md](csharp-relational.md).

## Not supported in this SDK

- **Query result assertions.** No helpers: assert on the `QueryResult` properties `IsSuccess`, `Data`, `IsAuthorized`, `IsValid`, `ValidationResults`, `IsReady`, `Paging` and `ChangeSet`.
- **Query caller or tenant.** `QueryScenario` has no caller or tenant setter: register an `ICurrentPrincipalAccessor` in `Services` before the first call.
- **Serialization round trip, correlation id, allowed validation severity, exposed exception details.** Prove binding and serialization through the HTTP host.
- **Response assertion.** Assert on the result's `Response` directly.
- **Simulated store refusal.** Seed the real conflicting fact so the in-process constraint refuses the append.
- **Read-model scenario observing another scenario.** Feed events with `ProcessEventsFor`, `CollectEventsFor` or `ProcessAppendedEvents`.
