<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/csharp.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Availability in a C# application

## Contents

- Rendered application wiring
- Host-supplied values
- Code-provided values
- Reading provided values in other bodies
- Refusal results
- Development switch
- Hand-written host and tooling

Names in the examples (`Fleet`, `region`, `entitlementActive`, `reportingOpen`) are illustrative.

## Rendered application wiring

A Stage-rendered application registers the generated provided-value resolvers, the availability gates and Showrunner GuestList as the audience source in its managed `Program.cs`. Do not edit that file. Put your registrations in `ConfigureServices` in `Customizations/Program.cs`. It runs after the generated registrations and before the host is built, so a registration there replaces a generated one.

## Host-supplied values

The rendered host registers `IHostContextValues` as a singleton `InMemoryHostContextValues` that starts empty. Until you supply a value, every `from host` value is absent. A gate that reads an absent `optional` value refuses with `NotAvailable`; a gate that reads an absent required value fails to decide, so the request returns a retryable `503`. Declare a host value `optional` unless the host always supplies it.

- **Fixed values.** Create an `InMemoryHostContextValues`, call `Set("<name>", value)` for each declared name, and register it as `IHostContextValues`.
- **Values from a store or the request.** Implement `IHostContextValues.Get(name, cancellationToken)`. Return `ContextValueOutcome.Present(value)` when you have the value and `ContextValueOutcome.Absent` when you do not. `Present(null)` counts as absent. Let a store failure throw: the request then fails with a retryable error, never a denial.
- `IHostContextValues` and `InMemoryHostContextValues` are in `Cratis.Arc.Availability.Context.Providers`. `ContextValueOutcome` is in `Cratis.Arc.Availability.Context`.

```csharp
// Customizations/Program.cs, for `provide entitlementActive Bool from host`
using Cratis.Arc.Availability.Context.Providers;

public partial class Program
{
    static partial void ConfigureServices(WebApplicationBuilder builder)
    {
        var values = new InMemoryHostContextValues();
        values.Set("entitlementActive", true);
        builder.Services.AddSingleton<IHostContextValues>(values);
    }
}
```

## Code-provided values

Stage admits a code `provide` only in C#: an inline `csharp` block or a `file` attachment under the `provide` line, with no `from`. The body becomes the body of a static `Provide(ProvideContext context)` method that returns the provided type as nullable. Return `null` for an absent value. Stage compiles the body against the model's read models, commands and concepts. It refuses a body that is not C# or does not compile with `STAGE-ESM-075`.

````screenplay
module Fleet
  provide reportingOpen Bool optional
    ```csharp
    return context.Occurred.Hour < 18;
    ```
````

`ProvideContext` has these members:

- `Arguments` (dynamic) and `ArgumentsAs<T>()`: the request input.
- `Tenant`, `Identity` and `Occurred`.
- `Values` (dynamic) and `ValuesAs<T>()`: only the provided values this body reads, already resolved for the request.

## Reading provided values in other bodies

- `CommandContext`, `QueryContext`, `RuleContext`, `PolicyContext` and `ProvideContext` all have `Values`, which holds provided values by name, and a typed `ValuesAs<T>()`. A value provided as `vessel` is read as `context.Values.Vessel`. `Values` is empty when the model provides nothing.
- `RuleContext` has `CausedBy`, not `Identity`. Do not route roles or claims through a provider into a rule.
- **Stage limit.** A rendered command handler body may read only its `Command` snapshot. Stage refuses a handler that reads ambient context, provided values included, with `STAGE-ESM-015`. A model whose handlers ignore its provided values still renders.

## Refusal results

The rendered application returns these on the command or query result. Test the reason as well as the status.

| Situation | Result |
| --- | --- |
| Closed or undecided offer, an absent `optional` value included | HTTP `403`, `IsAuthorized` false, `AuthorizationFailureReason` `NotAvailable` |
| Operator suspension | HTTP `403`, `IsAuthorized` false, `AuthorizationFailureReason` `Suspended` |
| Failed lookup, provider error, throwing body, or a required value absent while a gate is decided | HTTP `503`, `IsRetryable` true, `IsAuthorized` stays true |

On the running host, call a gated operation with otherwise valid input and an authorized caller. Arrange for its provider to return `ContextValueOutcome.Absent` with no suspension or other closed gate. Cover both declarations: `optional` gives `403`/`NotAvailable`, required gives `503`/`IsRetryable`. Neither runs the operation body.

## Development switch

The rendered application binds the configuration key `Availability:GrantAllDeclaredAudiences` to the engine's `AvailabilityOptions.GrantAllDeclaredAudiences`, together with the host's environment name. When it is true, every request holds every declared audience. It is allowed only in the `Development`, `Local`, `Test` and `Testing` environments, and the host refuses to start with it anywhere else.

## Hand-written host and tooling

- **Hand-written Arc host.** Call `WithAvailability()` on the Arc builder, or `AddArcAvailability()` on the services when there is no Arc builder. It registers an in-memory audience source, so register an `IAudienceSource` (`GetGrants`) over the product's records, and an `ISuspensionSource` (`GetDecisions`) when operators suspend parts. The full wiring belongs to `cratis-arc-host-application`.
- **Screen report in tooling.** `SemanticScreenAvailability.Evaluate` decides screen elements against a `SemanticAvailabilityState`, which takes the caller's audiences and, through `Suspended`, the suspended parts. Without that state it skips availability gates but still evaluates authorization against the caller, screen values and supplied read model state. With a state it can check audiences and suspensions, but leaves availability `when` conditions undecided.
