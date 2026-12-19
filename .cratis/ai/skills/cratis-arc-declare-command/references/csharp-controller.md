<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-controller.md -->
# C#: controller-based commands

Choose a controller action only when extending an existing MVC API or when MVC must own routing, binding and action-level control. The default is a model-bound `[Command]` (`references/csharp-handle.md`): only that form runs through the command pipeline and can be executed in-process.

Prerequisite: an ASP.NET Core host with Arc's MVC integration and controllers mapped.

```csharp
using Microsoft.AspNetCore.Mvc;

public record AddCartLine(Sku Sku, Quantity Quantity);

[Route("api/carts")]
public class CartsController(ICartService carts) : ControllerBase
{
    [HttpPost("add")]
    public CartLineId AddItemToCart([FromBody] AddCartLine command) =>
        carts.AddItem(command.Sku, command.Quantity);
}
```

- A `[HttpPost]` action's return value is wrapped in the same command result envelope a model-bound command produces. The request type is a plain body type, not a `[Command]`.
- The generated frontend proxy is named after the action method.
- **Validate route.** Arc adds `POST <route>/validate` for the action. It runs MVC binding and filters and skips the action body, so a precondition checked only inside the action or its service is not a pre-flight rule.
- **Validation.** Discovered FluentValidation validators and data annotations run during MVC model binding. Every failure they add blocks the action and reaches the result as an `Error`, whatever severity the rule declares.
- **Severity.** Do not build a warning or confirmation flow on a controller. `[TreatWarningsAsErrors]` (`Cratis.Arc`) on an action or controller is not a floor: a caller that sends `X-Ignore-Warnings: true` receives only `Error` results even where the attribute is declared. `X-Allowed-Severity` has no effect on controllers. Use a model-bound command instead (`cratis-arc-validate-command`). For a warning the caller confirms, put the rule in a validator and declare no floor: the caller first requests with allowed severity `Information`, then resends with `Warning` after confirming. Declare `[BlockOnValidationSeverity(ValidationResultSeverity.Warning)]` only when a warning must never be waived; that floor makes confirmation impossible.
- **State rules.** A validator for a controller body type cannot take a read model as a constructor parameter and cannot call `GetTenant()`, `GetCausedBy()` or `IsSystem()` on the validation context: it runs during model binding, outside the command pipeline. The first fails the request with `ReadModelValidatorRequiresCommandPipeline`; the second throws `OperationSnapshotUnavailable`, so the request fails instead of reporting a finding. When a rule depends on state, tenant or caller, convert the action to a model-bound command.
- **Authorization.** Use ASP.NET Core's own `[Authorize]` and `[AllowAnonymous]`; MVC authorization runs before body binding.
- **Native response.** `[AspNetResult]` (`Cratis.Arc`) on an action or controller returns the ASP.NET result as written, with no envelope, no validate route and no execution scopes. Use it to keep an existing response contract.
- **Binding.** `[FromRequest]` (`Cratis.Arc.ModelBinding`) binds one parameter from several request sources; see below. `[property: ExplicitOffset]` works on body properties. `[ApiController]` automatic problem responses can short-circuit before Arc and keep ASP.NET's shape.

What a controller action does not get:

- Command filters, `Provide`, generated values and response value handlers. Use MVC filters.
- Tuple or operation return handling: the returned value is the response as written. To run operations, execute a model-bound command through `ICommandPipeline` from the action; that command owns its own transaction.
- Approval (`[RequiresApproval]`) and the validate-only pipeline call.
- Execution scopes for validate requests and for requests refused by model-state validation.

## One model from body, route and query

`[FromRequest]` on an action parameter binds the JSON body first, then fills each property that still holds its CLR default from MVC's other sources (`[FromRoute]` or `[FromQuery]` on the property).

- A non-default body value wins over the route or query value.
- An initializer such as `= 1` or `= ""` survives binding and blocks fallback. Leave fallback-eligible properties nullable or at their CLR default, and apply business defaults after binding.
- It does not track field presence: an omitted field and an explicit `0`, `false` or `null` look the same.
- When the route value must be authoritative, reject or reconcile a different body value, or bind the route value as its own parameter.
- It is for MVC actions only and is not supported in trimmed or NativeAOT applications; model-bound commands bind their own input.
