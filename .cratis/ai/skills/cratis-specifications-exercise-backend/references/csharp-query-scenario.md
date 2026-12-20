<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-query-scenario.md -->
# Exercise a C# query through its pipeline

`QueryScenario<TReadModel>` from `Cratis.Arc.Testing` (namespace `Cratis.Arc.Testing.Queries`) runs a static query method on the read model through the real query pipeline: argument conversion, validation, authorization and dependency resolution. A direct method call exercises none of those.

- Use `await scenario.Perform(nameof(TReadModel.Method), arguments)` for a snapshot. It returns one `QueryResult`. Pass `QueryArguments` only when the query takes parameters. For an `ISubject<TReadModel>` or `ISubject<IEnumerable<TReadModel>>` query when only the initial result matters, `Perform` waits up to 30 seconds for the first emission and releases its subscription. A pending result does not prove an empty response.
- Choose `await scenario.Observe(nameof(TReadModel.Method))` when later emissions matter. It returns a `QueryObservation`. `Initial` holds the first result, including a pipeline rejection; `await observation.Next()` waits for the next one. Waiting for either the initial emission during `Observe` or the next emission can throw `TimeoutException` after five seconds unless a timeout is passed. Dispose the observation and scenario with `await using` so they release their resources before the spec ends.
- `Perform` rejects a query returning `IAsyncEnumerable<TReadModel>` with `StreamingQueryNotSupported`; use `Observe` for that shape.
- The scenario takes no principal argument on `Perform` or `Observe`. Register an `ICurrentPrincipalAccessor` in `scenario.Services` before the first call; a denial shows as `IsAuthorized == false`. Specify both an authorized and a denied caller. For a role-protected query, use an authenticated identity for both so only role membership differs.

```csharp
using System.Security.Claims;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.DependencyInjection;

sealed record SpecCaller(ClaimsPrincipal Current) : ICurrentPrincipalAccessor;
```

In setup: `scenario.Services.AddSingleton<ICurrentPrincipalAccessor>(new SpecCaller(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], authenticationType: "spec"))));`.
- Register a named policy the query's `[Authorize]` names with `scenario.Services.AddArcAuthorizationPolicy<TPolicy>("name")`; an unknown policy name fails at run time.
- Command and query scenarios keep an `ICurrentPrincipalAccessor`, `ICurrentPrincipalOverride` or `IAuthorizationPolicyRuntime` registered in `Services` instead of replacing it with the default. Supply the caller through the accessor, or through a policy runtime that selects the principal, never both: the two identities can disagree.

For Chronicle-backed seeding, reference `Cratis.Arc.Chronicle.Testing` in the spec project. Its discovered extender supplies the in-memory Chronicle services. Import `Cratis.Arc.Chronicle.Testing.Queries` to seed a row with `Given.ForEventSource(id).ReadModel(instance)` (`.ReadModel<TOther>(instance)` for another read model the query reads) or event history with `Given.ForEventSource(id).Events(...)`. The base `Cratis.Arc.Testing` package alone does not supply this seeding.

This example assumes an authorized static `Carrier.ById` query that reads the exact event source ID through `IReadModels` and returns one `Carrier`.

```csharp
using Cratis.Arc.Chronicle.Testing.Queries;
using Cratis.Arc.Queries;
using Cratis.Arc.Testing.Queries;

await using var scenario = new QueryScenario<Carrier>();
scenario.Given.ForEventSource(id).ReadModel(new Carrier(id, "Aster"));

var result = await scenario.Perform(nameof(Carrier.ById), new QueryArguments { ["id"] = id.Value });

result.IsSuccess.ShouldBeTrue();
((Carrier)result.Data).Id.ShouldEqual(id);
```

A successful result without the expected ID does not satisfy the query contract. A query restricted to an authentication scheme fails closed as unauthorized here, because selecting a scheme needs a live HTTP context: prove it in an HTTP-hosted spec. The scenario also has no tenant selector, unlike `CommandScenario.Tenant(...)`: a query runs under default tenant resolution. Prove tenant isolation and request authentication in an HTTP-hosted spec, and keep `QueryScenario` for the variants that need neither a scheme nor a chosen tenant.

Both `Perform` and `Observe` take optional `paging` (`Paging`) and `sorting` (`Sorting`) arguments after the query arguments and a `CancellationToken` last; `Observe` also takes a `timeout` for the first emission, and `Next(timeout)` one for the next. A scenario extender (`IQueryScenarioExtender`) can publish helpers through `scenario.Context`; the Chronicle package uses it for `Given`.

Events seeded through `Given.ForEventSource(id).Events(...)` run the application's own projection or reducer, including children and joins, so the query is proven against the model production would hold. A query method that calls `IReadModels.GetInstances<T>()` is the exception: its result fails with a message containing "not available in test scenarios" for seeded events and pinned instances alike, so prove that query against a running kernel. `GetInstanceById` and `Observe<T>()` are served. After `Observe`, seed further events and await `observation.Next()` to prove the query pushes the changed model.

## Observe what a command appends

A query scenario and a command scenario created independently have separate logs, so the observation never sees the command's appends and `Next()` times out. Share the command scenario's services and context with the query scenario before seeding or first using either one:

```csharp
using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Chronicle.Testing.Queries;
using Cratis.Arc.Testing.Commands;
using Cratis.Arc.Testing.Queries;

await using var commands = new CommandScenario<ChangeBalance>();
await using var queries = new QueryScenario<AccountBalance>();

foreach (var resource in queries.Context.Values.Distinct().OfType<IDisposable>()) resource.Dispose();
queries.Context.Clear();
queries.Services.Clear();
foreach (var service in commands.Services) queries.Services.Add(service);
foreach (var (key, value) in commands.Context) queries.Context[key] = value;
```

Then seed once with `queries.Given.ForEventSource(id).Events(...)` and run `await commands.Execute(...)`. `QueryScenario` has no mode switch and follows the command scenario's store, which the command type selects (the mode table is in [csharp-command-results.md](csharp-command-results.md)).

Default: after `Execute`, assert the updated content with `await queries.Perform(...)`. To also observe a query backed by `IReadModels.Observe<T>()`, subscribe before executing and await `Next()` only when the append changes the observed result. With effective `On`, a refold that runs inside the command's protected scope can terminate that observation, so verify delivery through the host instead. Do not lower the command's read protection to make the observation pass. Decision mode can also run with rollout `Off`; it still uses the shared log.

In legacy mode, `Perform` of an observable query after `Execute` also includes the append, but a query that reads one instance with `GetInstanceById` still returns the seeded state without the command's append.

Always assert `IsSuccess` on the result of `Next()` before its data: a failed result has no data, so a cast of `Data` alone hides the reason, which is in `ExceptionMessages`.

State each prior event exactly once. After sharing, `queries.Given` and `commands.Given` write to the same seeds: in decision mode both enter the one shared log, and in legacy mode the observation folds those seeds plus every successful append to the command's log, including events placed there with `commands.EventScenario.Given`. An event stated through two of those is folded twice, so counts and sums double. `commands.EventScenario` throws in decision mode.

An observed query merges a row pinned with `.ReadModel(instance)` by its identifier: `[Key]`, then `[Subject]`, then a property named `Id`. The pin wins over the instance projected from seeded events for that key. This proves which row the query emits, not transport or a live subscription. A pinned instance without a readable identifier, or with a null one, cannot be merged. `scenario.Observe` does not throw for it: the failure arrives as a failed query result carrying the `PinnedReadModelCannotBeObserved` message. Only code that calls `Observe<T>()` on the `IReadModels` resolved from `scenario.Services` itself gets the exception thrown. Where it arrives depends on when the instance was pinned:

| Pinned | Failed result |
| --- | --- |
| Before `Observe` | `observation.Initial` |
| After `Observe` | The result of the next `await observation.Next()` |

Assert `HasExceptions` and `ExceptionMessages` on that result when the failure is the behaviour under test. Otherwise seed events instead of pinning, or give the read model a key property.
