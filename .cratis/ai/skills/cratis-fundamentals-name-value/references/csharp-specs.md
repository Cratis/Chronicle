<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/references/csharp-specs.md -->
# Specs for generated values in C#

## Contents

- Setup
- Pin a generated value
- Keep scenarios strict or allow generation
- Fix the clock and tenant
- Pin a nested command's value
- Finish configuration before the first execution
- Prove a generated-identifier collision
- Prove a secret stays off causation
- Test a factory without Arc
- Gotchas

The examples reuse `PlaceOrder`, `OrderId`, `CustomerId`, `OrderPlaced` and `ApiKey` from the C# reference; the names are illustrative. Specs follow the Cratis specification style (`Specification`, `Establish`, `Because`, `Destroy`, `[Fact]`).

## Setup

- `Cratis.Arc.Testing`, namespace `Cratis.Arc.Testing.Commands`: `CommandScenario<TCommand>`, pins, `AllowGeneration()`, `Clock()`, `Tenant()`, `GeneratedValues`.
- `Cratis.Arc.Chronicle.Testing`, namespace `Cratis.Arc.Chronicle.Testing.Commands`: `ShouldHaveAppendedEvent`, `Given.ForEventSource(id).Events(...)`, `EventLog`. It is discovered automatically by the scenario.
- `scenario.Execute(command)` returns a `CommandResult`; failures, a missing pin included, come back in the result and are not thrown.

## Pin a generated value

```csharp
using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Specifications;
using Xunit;

public class with_a_pinned_order_id : Specification
{
    readonly CommandScenario<PlaceOrder> _scenario = new();
    readonly CustomerId _customer = new("cus_01m4t7txm0hrn5rwemy2dkwtgq");
    readonly OrderId _orderId = new(Guid.Parse("aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee"));
    CommandResult _result = null!;

    void Establish() => _scenario.PinGeneratedValue("orderId", _orderId);

    async Task Because() => _result = await _scenario.Execute(new PlaceOrder(_customer));

    void Destroy() => _scenario.Dispose();

    [Fact] void should_succeed() => _result.ShouldBeSuccessful();
    [Fact] void should_return_the_pinned_id() => ((CommandResult<OrderId>)_result).Response.ShouldEqual(_orderId);
    [Fact] Task should_place_the_order_on_the_pinned_id() =>
        _scenario.ShouldHaveAppendedEvent<PlaceOrder, OrderPlaced>(_orderId, @event => @event.Customer == _customer);
}
```

- `PinGeneratedValue(name, value)`: the name is case-sensitive and is the attribute's name, or the parameter name when the attribute has none.
- Pass the concept itself, not its underlying `Guid` or string. A wrong type or `null` fails execution with `PinnedGeneratedValueHasWrongType`; its message names the command, parameter and types, never the value.
- A pin bypasses `New()` but still passes the concept's validation, and is captured only after that succeeds.
- A pin supplies the same value on every execution of the scenario; it is not a queue.

## Keep scenarios strict or allow generation

Scenarios are strict: an unpinned generated parameter fails the command with `GeneratedValueNotPinned` as an exception result (`ShouldNotBeSuccessful()`, `ShouldHaveExceptions()`), not a validation failure. Its message shows the `PinGeneratedValue("orderId", …)` call to add.

When the exact value does not matter, call `AllowGeneration()` before executing. It covers every unpinned value in the scenario, nested commands included; explicit pins still win.

```csharp
var scenario = new CommandScenario<PlaceOrder>().AllowGeneration();
var first = await scenario.Execute(new PlaceOrder(customer));
var second = await scenario.Execute(new PlaceOrder(customer));

scenario.GeneratedValues.All<OrderId>("orderId").Count.ShouldEqual(2);
scenario.GeneratedValues.Last<OrderId>("orderId").ShouldEqual(((CommandResult<OrderId>)second).Response);
```

- `GeneratedValues.Last<T>(name)` returns the latest capture with that name and declared type and throws when there is none. `All<T>(name)` returns a read-only snapshot in resolution order, possibly empty.
- Both include validated pins and nested-command captures. Read with the parameter's declared type.

## Fix the clock and tenant

To test the factory rather than a fixed value, fix time and tenant and allow generation:

```csharp
var receivedAt = new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);
var scenario = new CommandScenario<ReserveTicket>()
    .Clock(receivedAt)
    .Tenant(new TenantId("north"))
    .AllowGeneration();
```

`ReserveTicket` is an illustrative command with a generated `TicketNumber`; assert `Value.StartsWith("T-2026-")` and `HasValidCheckDigit`.

- `Clock(instant)` replaces the scenario's `TimeProvider`: `ReceivedAt`, injected `TimeProvider.GetUtcNow()` and `GetLocalNow()` return that instant. Timers, elapsed-time measurement, `DateTimeOffset.UtcNow` and `TimeProvider.System` stay real.
- `Tenant(tenant)` (`TenantId` from `Cratis.Arc.Tenancy`) scopes execution and validation to that tenant and restores the caller's tenant afterwards.
- Both apply to nested commands and stay local to the scenario.
- A fixed clock does not fix the random part of UUID v7, ULID or TypeID: assert the time part and format, or pin the whole concept.
- `Clock(default)` does not mean the system clock: context generation then fails with `MissingGenerationTime`.

## Pin a nested command's value

Pins belong to a command type and a name. For a command invoked from the scenario's command through `ICommandPipeline`, name both types:

```csharp
_scenario.PinGeneratedValue<CheckOutCart, PlaceOrder>("orderId", _orderId);
```

Here `_scenario` is a `CommandScenario<CheckOutCart>`. The child's pin leaves a same-named parameter on the parent alone. Captures from both commands appear in `GeneratedValues` in resolution order; give them distinct names when `Last` and `All` must tell them apart.

## Finish configuration before the first execution

- After the first `Execute`, even a failed one or one without generated parameters, pins, `AllowGeneration()`, `Clock()` and `Tenant()` throw `GeneratedValuesMustBePinnedBeforeExecution`. Use a new scenario for a different configuration.
- `Validate` neither generates nor freezes pins, but it initializes services, so a later `Clock()` throws `ScenarioClockMustBeConfiguredBeforeInitialization`. Configure the clock before validating too.

## Prove a generated-identifier collision

A guarded generated parameter makes a typed scenario use its in-process event log for decisions; seed that log and pin the occupied id.

```csharp
using Cratis.Arc.Validation;

await using var scenario = new CommandScenario<PlaceOrder>();
var occupied = new OrderId(Guid.Parse("fb6dd43a-b161-44b1-9baa-7b2e4a071680"));
scenario.PinGeneratedValue("orderId", occupied);
scenario.Given.ForEventSource(occupied).Events(new OrderPlaced(customer));
var tailBefore = await scenario.EventLog.GetTailSequenceNumber();

var result = await scenario.Execute(new PlaceOrder(customer));

result.ValidationResults.Single().Reason.ShouldEqual(ValidationResultReason.ConcurrencyViolation);
result.ValidationResults.Single().ReasonDetail.ShouldEqual("GeneratedIdentifierCollision");
(await scenario.EventLog.GetTailSequenceNumber()).ShouldEqual(tailBefore);
```

- Seed the same id in another stream or with another event type too when the command routes its events; that history must still collide.
- A `CommandScenario<object>` cannot select this from declarations: call `EnableDecisionReads()` before seeding or executing. Seeding a pinned guarded id without it fails with `GeneratedIdentifierCollisionRequiresDecisionReads`.
- `Unguarded` parameters enable no freshness protection, so there is no collision to prove.

## Prove a secret stays off causation

Read the causation of the appended event; `RevokeApiKey(CustomerId Customer, ApiKey Key)` is an illustrative command.

```csharp
using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Chronicle.EventSequences;

var result = await scenario.Execute(new RevokeApiKey(customer, apiKey));
var appended = (List<AppendedEventWithResult>)scenario.Context[ChronicleCommandScenarioExtender.AppendedEventsKey];
var causation = appended.Single().Event.Context.Causation.Last().Properties;

causation.ContainsKey("key").ShouldBeFalse();
causation.Values.Any(value => value.Contains(apiKey.Value, StringComparison.Ordinal)).ShouldBeFalse();
```

This proves causation only, which is all `[NotAudited]` covers; payloads, responses and logs need their own checks.

## Test a factory without Arc

- Behaviour that receives a value: construct the concept from a known literal and pass it in. There is no seed for `GenerateValue`.
- The contract: `static T Create<T>() where T : IGeneratable<T> => T.New();` then assert length and alphabet, never an exact random value.
- A context factory: call `TicketNumber.New(new GenerationContext(fixedInstant, GenerationContext.DefaultTenant))` and assert the date part and `HasValidChecksum`.
- Input-driven factories need no pin: assert the exact `UuidV5` result for a fixed namespace and name, or the exact `Sha256` digest of fixed text.

## Gotchas

- Pin with literals (`new OrderId(Guid.Parse("…"))`, `new CustomerId("cus_…")`). A pin built from `OrderId.New()` changes every run and cannot be recovered when a Screenplay model is generated from the specs; computed, repeated, conditional or nested pins and `AllowGeneration()` also leave the scenario out of that model.
- A pin's text must match the strategy's shape (TypeID prefix and suffix, ULID case, NanoID alphabet and size) if the specs feed Screenplay; Arc itself only applies concept validation.
- Re-pinning an occupied guarded id keeps failing; that is the collision spec, not a retry.
- Do not log `GeneratedValues` captures in specs that handle secrets.
