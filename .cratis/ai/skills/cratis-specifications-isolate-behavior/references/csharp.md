<!-- cratis-ai-managed: skills/cratis-specifications-isolate-behavior/references/csharp.md -->
# Cratis Specifications in C#

## Contents

- Where the setup and run sections are
- A specification
- Common mistakes
- Lifecycle methods
- Given contexts
- Substitutes
- Capture an expected exception
- Wait for a signal
- Assertions
- Decisions and validators without a pipeline
- Usings and values
- Analyzers
- Not supported in this SDK

Names such as `Parcel`, `Tariff` and `WeighParcel` are illustrative; the application's own domain language replaces them.

## Where the setup and run sections are

Choose the package, Default project, Run and select, Skip a fact, Native runner, Project switches, Diagnose slow specs, and Shared resources are in [csharp-running.md](csharp-running.md). Read it when creating, configuring, running, filtering or speeding up a spec project.

## A specification

`for_Tariff/when_pricing_a_parcel/and_it_is_oversized.cs`:

```csharp
using Cratis.Specifications;
using Xunit;

namespace Shipping.for_Tariff.when_pricing_a_parcel;

public record Parcel(int Weight, int LongestSide);
public record Price(decimal Amount, string Currency);
public record Tariff(decimal basePrice, decimal oversizeSurcharge)
{
    public string Currency => "USD";
    public Price PriceFor(Parcel parcel) => new(basePrice + (parcel.LongestSide > 150 ? oversizeSurcharge : 0m), Currency);
}

public class and_it_is_oversized : Specification
{
    Tariff _tariff = null!;
    Price _price = null!;

    void Establish() => _tariff = new Tariff(basePrice: 40m, oversizeSurcharge: 15m);

    void Because() => _price = _tariff.PriceFor(new Parcel(Weight: 3, LongestSide: 180));

    [Fact] void should_add_the_surcharge() => _price.Amount.ShouldEqual(55m);
    [Fact] void should_keep_the_currency() => _price.Currency.ShouldEqual("USD");
}
```

- `Specification` comes from the framework package (namespace `Cratis.Specifications`); every package exposes the same name.
- Facts use the framework's own attribute: `[Fact]` (may stay private) with xUnit; `[Test]` on a **public** method with NUnit and TUnit. With the native runner a method named `should_*` is a fact without an attribute; `Cratis.Specifications.FactAttribute` (`[Fact]`) is also accepted.
- Facts are parameterless instance methods returning `void`, `Task` or `ValueTask`.
- Readable names display this fact as `Tariff › when pricing a parcel › and it is oversized › should add the surcharge`; filters still match the code names.

## Common mistakes

- Keep alternatives under one `when_` folder. `with_<condition>` and `without_<condition>` make a useful presence/absence pair; `and_<condition>` is also valid.
- Do not call a base `Establish` or put `Because` in shared givens; base setup already runs.
- Do not act again in a fact: assert the result saved by the concrete action.

## Lifecycle methods

| Method | Phase | Rules |
| --- | --- | --- |
| `Establish()` (alias `Given()`) | Setup | Runs once before the first fact; one per type in the chain, base type first |
| `Because()` (alias `When()`) | Action | Runs after setup; declare it only on the concrete specification to perform one action |
| `Destroy()` | Teardown | Runs once after the last fact in the shared lifecycle; base type first |

- Parameterless, non-generic instance methods, usually private, found by name. Use `void`, `Task` or `ValueTask`; `async void` is never valid. The adapters' reflection-based lifecycle also awaits `Task<T>` and `ValueTask<T>` and discards the result; the native runner rejects those return types at discovery. Store the action's result in a field instead.
- All phases, including the action, run separate declarations base first. A virtual override runs once through virtual dispatch at the original declaration's position; a `new` declaration adds another call. Never call a base lifecycle method explicitly: a separate base declaration already runs, and an override replaces it.
- Pick `Establish`/`Because` or `Given`/`When` for the project. Declaring both names of one phase on one type throws `AmbiguousLifecycleMethod`; different names on base and derived types work.
- An `OperationCanceledException` thrown in a phase surfaces as `SpecificationCancelledException`.
- Failure: a failing `Establish` or `Because` fails every fact of the class with that exception. A `Destroy` or disposal failure is reported separately from the facts as a class cleanup failure (the native runner adds one separate failed result for the class).
- Disposal: a specification may implement `IDisposable` or `IAsyncDisposable`. `Destroy` runs once, then disposal runs once even if `Destroy` failed; `IAsyncDisposable` wins when both exist. With TUnit never implement either (TUnit disposes the shared instance after every fact); keep cleanup in `Destroy`.
- Shared lifecycle: one instance serves all facts and facts may run concurrently. Facts only read: no field assignment, no `Add`/`Clear`, no `Dispose`, no `Returns` on a substitute, no second call of the action.

When a fact truly must mutate, move the mutation into `Because` or `Establish`, or split the class. With the xUnit packages only, a class or the whole assembly can get a fresh instance per fact (then `Establish`, `Because`, `Destroy` and disposal run around each fact):

```csharp
[PerFactSpecificationLifecycle]
public class when_draining_the_queue : Specification { /* ... */ }
```

`[assembly: PerFactSpecificationLifecycle]` or the project switch `CratisSpecificationsSharedLifecycle=false` does the same for every class. xUnit also falls back automatically for a theory or data-row fact, custom `IAsyncLifetime` initialization, anything other than one public constructor, or a constructor parameter that is not an xUnit fixture (for example `ITestOutputHelper`). Fixture constructor parameters alone do not prevent sharing.

## Given contexts

A context lives in a `given` folder and namespace, derives from `Specification` (or another context) and holds setup only: no `Because`, no facts.

```csharp
// for_Dispatcher/given/all_dependencies.cs
namespace Shipping.for_Dispatcher.given;

public class all_dependencies : Specification
{
    protected ICarrierGateway _carriers;
    protected IClock _clock;

    void Establish()
    {
        _carriers = Substitute.For<ICarrierGateway>();
        _clock = Substitute.For<IClock>();
    }
}

// for_Dispatcher/given/a_dispatcher.cs
public class a_dispatcher : all_dependencies
{
    protected Dispatcher _dispatcher;

    void Establish() => _dispatcher = new(_carriers, _clock);
}

// for_Dispatcher/when_dispatching/and_the_carrier_is_closed.cs
public class and_the_carrier_is_closed : given.a_dispatcher
{
    DispatchResult _result;

    void Establish() => _carriers.IsOpen(Arg.Any<CarrierId>()).Returns(false);

    void Because() => _result = _dispatcher.Dispatch(new Parcel(Weight: 3, LongestSide: 40));

    [Fact] void should_hold_the_parcel() => _result.ShouldEqual(DispatchResult.Held);
    [Fact] void should_not_book_a_pickup() => _carriers.DidNotReceive().Book(Arg.Any<Parcel>());
}
```

Each `Establish` in the chain runs, base first. A `virtual` lifecycle method overridden in a derived type runs once, through the override. Keep chains to two or three levels.

## Substitutes

Substitutes come from NSubstitute, the application's choice, not part of Cratis Specifications.

```csharp
_carriers = Substitute.For<ICarrierGateway>();
_carriers.RateFor(Arg.Any<Parcel>()).Returns(new Rate(12m));
_carriers.Book(Arg.Is<Parcel>(parcel => parcel.Weight > 30)).Throws(new CarrierRefused());
_carriers.Received(1).Book(Arg.Any<Parcel>());
_carriers.DidNotReceive().Cancel(Arg.Any<ParcelId>());
```

Configure substitutes in `Establish`. `Received()`/`DidNotReceive()` in a fact is a read and is allowed; reconfiguring a substitute in a fact mutates the shared context.

## Capture an expected exception

```csharp
public class and_the_weight_is_negative : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => new Parcel(Weight: -1, LongestSide: 10));

    [Fact] void should_refuse_the_weight() => _error.ShouldBeOfExactType<InvalidParcelWeight>();
}
```

| Call | Returns |
| --- | --- |
| `Catch.Exception(Action)` | The thrown exception, or `null` when nothing was thrown |
| `Catch.Exception<T>(Action)` | The exception when it is a `T`, else `null`; any other exception type propagates and fails the action phase |
| `await Catch.Exception(Func<Task>)` | The exception from an awaited action, or `null` |

- A lambda returning a `Task` binds to the awaitable form: always `await` it, or `_error` holds a task, not an exception.
- Never pass an `async` lambda to `Catch.Exception<T>`: it becomes `async void` and the exception escapes. Use `await Catch.Exception(...)` and assert the type.
- Never use `try`/`catch` in `Because`, and never assert inside it.

## Wait for a signal

When the outcome arrives on another thread, await a signal the collaborator completes, under a deadline. The deadline turns a hang into a named failure; `Thread.Sleep` and a bare `Task.Delay` never belong in a spec.

```csharp
readonly TaskCompletionSource<Parcel> _booked = new(TaskCreationOptions.RunContinuationsAsynchronously);

void Establish() =>
    _carriers.When(_ => _.Book(Arg.Any<Parcel>())).Do(call => _booked.TrySetResult(call.Arg<Parcel>()));

async Task Because()
{
    _dispatcher.Start();
    _result = await _booked.Task.WaitAsync(TimeSpan.FromSeconds(5));
}
```

For time-dependent logic, inject `TimeProvider` and advance a fake one instead of waiting.

## Assertions

Extension methods in `Cratis.Specifications`, identical in every package. A `null` actual value fails with a readable message instead of throwing `NullReferenceException`.

| Family | Assertion | Passes when |
| --- | --- | --- |
| Equality | `ShouldEqual(expected)` / `ShouldNotEqual(expected)` | Values are equal / differ |
| | `ShouldNotBeSimilar(expected)` | Same check as `ShouldNotEqual`; prefer `ShouldNotEqual` |
| | `ShouldBeSame(expected)` / `ShouldNotBeSame(expected)` | Same / different reference |
| | `ShouldBeNull()` / `ShouldNotBeNull()` | Null / not null; after `ShouldNotBeNull` the compiler treats the value as non-null |
| | `ShouldBeTrue()` / `ShouldBeFalse()` | On a `bool` |
| | `ShouldMatch(value => ...)` | The `Func<T, bool>` holds for the value |
| Comparison | `ShouldBeGreaterThan`, `ShouldBeGreaterThanOrEqual`, `ShouldBeLessThan`, `ShouldBeLessThanOrEqual` | Ordering of two `IComparable` values |
| | `ShouldBeInRange(low, high)` / `ShouldNotBeInRange(low, high)` | Inside / outside the inclusive range |
| Collection | `ShouldBeEmpty()` / `ShouldNotBeEmpty()` | No items / at least one |
| | `ShouldContain(item)` / `ShouldNotContain(item)` | The item is present / absent |
| | `ShouldContain(a, b, ...)` or `ShouldContain(items)` | Every listed item is present; extra items allowed |
| | `ShouldContain(item => ...)` / `ShouldNotContain(item => ...)` | Some / no item matches |
| | `ShouldContainOnly(items)` | Exactly these items in any order; duplicates count |
| | `ShouldContainSingleItem()` | Exactly one item |
| | `ShouldContainSingleMatching(item => ...)` | Exactly one item matches |
| | `ShouldEachConformTo(item => ...)` | Every item matches |
| | `ShouldEqual(items)` / `ShouldEqualInOrder(items)` | Same items in the same order |
| | `ShouldEqualInAnyOrder(items)` | Same items in any order; duplicates count |
| Dictionary | `ShouldContain(key)` / `ShouldNotContain(key)` | The key is present / absent; assert a value with `_map[key].ShouldEqual(...)` |
| String | `ShouldContain(text)` / `ShouldNotContain(text)` | Substring present / absent; pass `StringComparison.Ordinal` for exact text (the default is current culture) |
| Type | `ShouldBeOfExactType<T>()` | Runtime type is exactly `T` |
| | `ShouldBeAssignableFrom<T>()` / `ShouldBeAssignableFrom(type)` | The value is an instance of `T` (derived types and interfaces pass) |

- Equality: `IEquatable<T>` types (records, concepts) use their own equality; otherwise dictionaries compare entries and sets compare items regardless of order, other sequences compare element by element in order, nested collections included.
- Collection overloads take a sequence or a `params` list. Predicates are `Func<T, bool>`; wrap a `Predicate<T>` in a lambda.
- A failed assertion throws the framework's own exception: `XunitException` with xUnit, `AssertionException` with NUnit, `SpecificationAssertionException` (with `Expected` and `Actual`) with TUnit, the native runner, or when the assertion-failure registration is switched off. In NUnit, a failing `Should*` inside `Assert.Multiple` stops that block.

## Decisions and validators without a pipeline

Reference `Cratis.Arc.Testing` (and `Cratis.Arc.Chronicle.Testing` for routed events). These assertions run no authorization, discovery, dependency provision or filters; for those use a command scenario from `cratis-specifications-exercise-backend`. They throw `CommandDecisionAssertionException` or `ValidatorAssertionException` with the actual value described.

```csharp
using Cratis.Arc.Testing.Commands;
using Cratis.Arc.Validation;
using Cratis.Monads;

public class and_the_parcel_is_too_heavy : Specification
{
    Result<ParcelWeighed, ValidationResult> _decision;

    void Because() => _decision = new WeighParcel(new Weight(80)).Handle();

    [Fact] void should_refuse_by_rule() =>
        _decision.ShouldHaveValidationErrorBecauseOf(ValidationResultReason.Rule);
}
```

```csharp
using Cratis.Arc.Testing.Commands;

public class and_the_parcel_is_light : Specification
{
    ParcelWeighed _event;

    void Because() => _event = new WeighParcel(new Weight(3)).Handle()
        .ShouldBeAccepted()
        .ShouldBeEvent<ParcelWeighed>();

    [Fact] void should_carry_the_weight() => _event.Weight.ShouldEqual(new Weight(3));
}
```

A `Handle()` returning `Result<TEvent, ValidationResult>` can return the event or `ValidationResult.Error(message, reason: ...)` directly; both convert implicitly.

| Assertion (namespace `Cratis.Arc.Testing.Commands`) | On | Passes when; returns |
| --- | --- | --- |
| `ShouldBeEvent<TEvent>(predicate?)` | Any returned value | One value of exactly `TEvent` (unwrapping the active branch of a result; tuples and collections refused); the event |
| `ShouldBeEventAssignableTo<TEvent>(predicate?)` | Any returned value | Same, accepting derived types and interfaces |
| `ShouldContainEvent<TEvent>(predicate?)` | Tuple, collection or result | First exact-type match anywhere; does not check uniqueness |
| `ShouldContainEventAssignableTo<TEvent>(predicate?)` | Same | Same, accepting assignable types |
| `ShouldBeAccepted()` | `Result<T, ValidationResult>` | Accepted with a non-null value; the value |
| `ShouldBeRejected()` | `Result<T, ValidationResult>` | Rejected, any severity; the `ValidationResult` |
| `ShouldHaveValidationErrorBecauseOf(reason)` | `Result<T, ValidationResult>` | The rejection's `Reason` equals a `ValidationResultReason`: `Rule`, `ConcurrencyViolation`, `ConstraintViolation`, `ValidatorFailed`, `DependencyUnavailable`, `MalformedRequest`, `FrameworkFailure`. Default way to identify a refusal |
| `ShouldBeRejected(reason)` | `Result<T, ValidationResult>` | The message equals the text (ordinal, case-sensitive); only when the wording is the promise |

Validators, namespace `Cratis.Arc.Testing.Validation`, on any `IValidator<TCommand>`:

```csharp
[Fact] void should_refuse_a_zero_weight() =>
    new WeighParcelValidator().ShouldReject(new WeighParcel(new Weight(0)), "Weight must be positive");
```

- `ShouldAccept(command)` passes with no failures of any severity; `ShouldReject(command, because)` needs at least one failure whose message equals `because` exactly. Warnings count.
- The command is set on the validation context, so `WhenCommand` rules run. A validator with asynchronous rules needs `await ShouldAcceptAsync(command, token?)` / `await ShouldRejectAsync(command, because, token?)`; the synchronous forms fail and name the async helper. Validator exceptions propagate.

Routed events, namespace `Cratis.Arc.Chronicle.Testing.Commands`, for a returned `EventForEventSourceId`:

```csharp
_routed.ShouldTarget(_parcelId).ShouldBeEvent<ParcelWeighed>(weighed => weighed.Weight == new Weight(3));
_routedEvents.ShouldContainEvent<ParcelWeighed>(_parcelId);
```

- `ShouldTarget(eventSourceId)` returns the wrapper; `ShouldBeEvent<TEvent>(predicate?)` and `ShouldBeEventAssignableTo<TEvent>(predicate?)` assert its payload.
- On a sequence: `ShouldContainEvent<TEvent>(predicate?)` searches every target, `ShouldContainEvent<TEvent>(eventSourceId, predicate?)` one target; the assignable form `ShouldContainEventAssignableTo<TEvent>(eventSourceId, predicate?)` always takes the target.

Declared operation: when `Handle()` returns an operation (for example a tuple of response and operation record), assert it by value with `_decision.Operation.ShouldEqual(new ReserveSlot(_slotId))`; `Handle()` never executes it. An operation's `Execute(...)`/`Compensate(...)` may be called directly with substitutes in a plain specification to specify the adapter; whether Arc executes or compensates it belongs to the command scenario.

These assertions prove the decision, not an append.

## Usings and values

- Put `Xunit` (or `NUnit.Framework`/`TUnit.Core`), `NSubstitute` and `Cratis.Specifications` in one global-usings file for the spec project; the packages add no implicit usings. A spec namespace nested under the subject's namespace needs no using for it.
- Prefer a concept's own sentinel (`NotSet`, `New()`) over `Guid.Empty` or `string.Empty`.

## Analyzers

They ship with `Cratis.Specifications` and run by default. Fix the cause; lower one rule in `.editorconfig` (`dotnet_diagnostic.CRSPEC0012.severity = none`) only for a deliberate, documented exception. No rule has its own project switch; `.editorconfig` lowers one rule. To turn them off, use the project switch `CratisSpecificationsAnalyzers` (csharp-running.md), never `ExcludeAssets`: `ide` keeps them in IDE design-time builds and drops them from command-line and CI builds; `false` drops them everywhere. CRSPEC analyzers come only from the `Cratis.Specifications` package itself; adapter and runner packages do not carry them. `ExcludeAssets="analyzers"` on an adapter or runner reference therefore does not turn CRSPEC off, and on `Cratis.Specifications.Runner` it removes the runner's source generator instead (which also reports `CRSPEC0010`/`CRSPEC0011`), so no specification is registered. `RunAnalyzers=false` or `RunAnalyzersDuringBuild=false` turns off every analyzer, not only CRSPEC.

| Id | Severity | Reports |
| --- | --- | --- |
| `CRSPEC0001` | Warning | A test method not named `should_*` |
| `CRSPEC0002` | Warning | More than one specification in a file |
| `CRSPEC0003` | Warning | A test method declared on a `given` context (it never runs there) |
| `CRSPEC0004` | Warning | A `should_*` method without a test attribute (adapters) |
| `CRSPEC0005` | Warning | An explicit `base.Establish()`/`Because()`/`Destroy()` call |
| `CRSPEC0006` | Warning | A specification with test methods that is not public |
| `CRSPEC0007` | Warning | `Because` on a `given` context |
| `CRSPEC0008` | Error | A fact that provably modifies the shared context |
| `CRSPEC0009` | Error | Both alias names of one phase on a type |
| `CRSPEC0010` | Error | `async void` fact or lifecycle method (native runner) |
| `CRSPEC0011` | Warning | A method the native runner must call through reflection; make it `public` or `internal` |
| `CRSPEC0012` | Warning | A fact calling a member that probably changes the shared context (`Handle`, `Execute`, `Dequeue`) |
| `CRSPECEXP01` | Experimental | Use of the shared resources API |

## Not supported in this SDK

- Typed asynchronous capture: no `Catch.Exception<T>(Func<Task>)` — `await Catch.Exception(...)`, then `ShouldBeOfExactType<T>()`.
- Per-fact lifecycle with NUnit, TUnit or the native runner — move the mutation into `Establish`/`Because` or split the class.
- Disposable specifications with TUnit — clean up in `Destroy`.
- Theories, data rows, xUnit fixtures, traits and categories in the native runner — one specification class per case, setup in `Establish`; select with the tree filter, identifier or shard.
- `SpecificationContext.CancellationToken` outside the native runner — pass a token the subject owns or `CancellationToken.None`.
- A dictionary value or exception-message assertion — assert the value directly (`_map[key].ShouldEqual(...)`); identify refusals by type or reason kind.
- Shared resources across processes or shards — each process starts its own.
