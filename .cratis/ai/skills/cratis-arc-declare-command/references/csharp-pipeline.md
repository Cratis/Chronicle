<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-pipeline.md -->
# Route, context and pipeline of a command in C#


## Route, discovery and transport

The route is derived from the namespace and type name under the `api` prefix. `ArcOptions.GeneratedApis` changes the convention for the whole host: `RoutePrefix` (default `api`), `SegmentsToSkipForRoute` (default zero), and `IncludeCommandNameInRoute` (default true). For example, `builder.AddCratisArc(options => options.GeneratedApis.RoutePrefix = "service")` changes the prefix for generated routes.

| Attribute | Effect |
| --- | --- |
| `[Path("/api/carts/open")]` (`Cratis.Arc.Queries.ModelBound`) | Literal route for this command and its `/validate` sibling. Not prefixed, not inherited, no route templates, no trailing `/`. Use only when the derived route is wrong. |
| `[ExcludeFromDiscovery]` (`Cratis.Arc`) | Hides the command from the command catalog and OpenAPI. The endpoint stays callable; it is not a security boundary. Inherited. |
| `[ProtocolOnly]` | No HTTP execute or validate route, no catalog entry, no generated proxy. The command still runs through the full pipeline in-process and from protocol adapters. Not inherited, not an authorization bypass. |
| `[EndpointGroup("name")]` (`Cratis.Arc`) | Places the command in a named endpoint group configured on the host. |

```csharp
[Command]
[ProtocolOnly]
public record ExpireAbandonedCarts(DateTimeOffset OlderThan)
{
    public Task Handle(ICartService carts) => carts.Expire(OlderThan);
}
```

## Command context

`CommandContext` describes one execution. Filters, response value handlers and execution scopes receive it as an argument; elsewhere inject `ICommandContextAccessor` and read `Current` (it throws outside an execution).

| Member | Meaning |
| --- | --- |
| `CorrelationId` | Identifies the execution; also on the result. |
| `Type`, `Command` | The command type and instance. |
| `ReceivedAt` | When the command was received. Use it instead of reading the clock. |
| `AuthorizedPrincipal` | Set only when scheme authentication selected an authenticated principal that differs from the original caller; otherwise `null`, even when a scheme selected an equivalent principal. Read the caller from `ICurrentPrincipalAccessor.Current` (`Cratis.Arc.Authorization`), not from this. |
| `Dependencies` | Resolved `Provide` values and handler arguments; empty during filters. |
| `Values` | Case-insensitive extension values, shared across the execution. |
| `GeneratedValues` | Captures of `[GeneratedValue]` parameters. |
| `ProvidedValues`, `ValuesAs<T>()` | Values supplied by the application's context value providers shared with queries and availability; `ValuesAs<T>()` reads them as a typed record. Distinct from `Values`. |
| `SliceLocation` | The slice the command belongs to, resolved from its namespace. |
| `AllowedSeverity` | The caller's requested severity threshold, if any. |
| `Response` | The selected response; available only after `Handle`. |
| `ServiceProvider`, `CancellationToken` | The command's scope and token. |

`context.GetResolvedKey()` returns the command key Arc resolved for state lookup. It is `null` or empty when the command carries no usable key (Chronicle supplies an empty string for an unspecified event source ID), so check with `string.IsNullOrEmpty`. Use it in a filter or execution scope that needs the command's target.

Contribute values with `ICommandContextValuesProvider`; it is discovered automatically.

```csharp
public class ChannelValuesProvider(ISalesChannel channel) : ICommandContextValuesProvider
{
    public CommandContextValues Provide(object command) => new()
    {
        ["Shop.SalesChannel"] = channel.Current
    };
}
```

Providers run for execution and for validate-only requests, before authorization filters: keep them cheap, repeatable and free of writes, and prefix keys the application owns. Context values are application data, not trusted identity; read identity from `ICurrentPrincipalAccessor`.

## Policy gates and pipeline extensions

- Put `[Authorize(Policy = "ManageCarts")]` from `Cratis.Arc.Authorization` on the model-bound command, or `[AllowAnonymous]` for a deliberately public command. Use `cratis-arc-authorize-request` (where installed) for the policy. Do not substitute availability for authorization.
- With typed availability configured (`services.AddArcAvailability()`), `[Available<CartManagement>]` requires a block, `[AvailableFor<Staff>]` an audience, and `[AvailableWhen<WarehouseOpen>]` a condition. Separate attributes must all pass.
- Validation normally blocks errors. `[BlockOnValidationSeverity(ValidationResultSeverity.Warning)]` on the command or the assembly makes warnings block too. `[TreatWarningsAsErrors]` applies to controller actions only and has no effect on a model-bound command. `[AllowCallerValidationSeverity(ValidationResultSeverity.Warning)]` opts the command into caller-selected strictness up to that limit. These govern validation and a `ValidationResult` returned beside an operation, not a `ValidationResult` returned on its own by `Handle`.
- For infrastructure-supplied parameters implement a parameter resolver (`Cratis.Arc.DependencyInjection`); it is discovered, so no registration is needed. The first resolver that owns a parameter wins; if none owns it, the container resolves the type. A null for a non-nullable parameter fails as an unresolvable dependency whether a resolver or the container supplied it; a nullable one receives null.
  - Synchronous lookup: implement `ICanResolveParameterDependency.TryResolve(IServiceProvider services, ParameterInfo parameter, out object? dependency)`; return `true` for parameters you own and `false` for the rest.
  - Asynchronous lookup: implement `IAsyncParameterDependencyResolver` and `ValueTask<ParameterDependencyResolution> Resolve(IServiceProvider, ParameterInfo)`. Await the lookup and return `ParameterDependencyResolution.Resolved(value)` for every parameter you own (also when the value is null), `NotResolved` otherwise. `Handle()` and `Provide()` binding awaits `Resolve`. The interface extends `ICanResolveParameterDependency`, and consumers that cannot await, such as validator constructors, still call `TryResolve`. Keep the same ownership rule there: return `true` for owned parameters (with a synchronously obtained value, or null) and `false` only for parameters you do not own.
- Use `IAvailabilityCommandFilter` for availability, `IAuthorizationCommandFilter` for access, `ICommandFilter` for ordinary pre-execution checks. For example, an access filter's `Task<CommandResult> OnExecution(CommandContext context)` can return `Task.FromResult(allowed ? CommandResult.Success(context.CorrelationId) : CommandResult.Unauthorized(context.CorrelationId))` using its computed verdict. An exception result isn't an authorization denial.
- Filters run in three groups: availability, then authorization, then the ordinary filters, which include validation. Execution stops at the first blocking result. Over HTTP a failed command answers with the first status that applies: 403 not authorized, 400 not valid (including a malformed body, or a required read model with no record for a usable key), 503 retryable, otherwise 500 (including a required dependency that resolved to nothing for any other reason); an exception response mapping can replace the status.
- To bracket execution (ambient state, commit on success, release resources) implement an execution scope (`Cratis.Arc.Commands`); `cratis-arc-invoke-command` (where installed) covers the lifecycle.
- To turn a known exception type escaping any command into a different failure, such as a validation finding, implement `ICommandExceptionMapper` (`Cratis.Arc.Commands`); `cratis-arc-invoke-command` (where installed) covers the contract. `IExceptionResponseMapper` only sets an HTTP status, an error code and optional headers (such as a retry delay) and cannot produce member findings.

## Analyzers

`ARC0002` warns about a command-shaped type without `[Command]`, `ARC0003` reports a public instance `Handle` that takes a `[Command]` type as a parameter on a type without `[Command]` (static classes and types named `*Extensions`, `*Helper` or `*Helpers` are skipped), and `ARC0004` reports a command without a public instance `Handle`. `ARC0005` flags a `Provide` value that `Handle` does not consume. `ARC0006` flags a non-nullable read-model dependency so that "required" is a deliberate choice. Generated-value diagnostics are in `cratis-fundamentals-name-value` (where installed); the full list is in `cratis-code-review` (where installed).
