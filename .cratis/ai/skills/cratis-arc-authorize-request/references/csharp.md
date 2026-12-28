<!-- cratis-ai-managed: skills/cratis-arc-authorize-request/references/csharp.md -->
# C#: authorize an Arc command or query

## Contents

- Protect the operation
- Register a policy or fallback
- Custom authorization filter
- Delegated (on-behalf) sessions
- Common mistakes
- Trusted background work
- Not supported in this SDK

Start with a mapped Arc operation and a host that validates credentials and supplies a `ClaimsPrincipal`. On ASP.NET Core configure the application's authentication handler and authorization services, and run authentication before authorization. An identity-details provider or a client-supplied owner ID is not proof of identity. Names below are illustrative.

## Protect the operation

Add `[Authorize]` from `Cratis.Arc.Authorization` to the command type for sign-in. Put it on a read-model type for a shared query rule. An operation with no declaration and no fallback is open.

```csharp
using System;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;

[Command]
[Authorize]
public record ChangeShift(Guid ShiftId, DateTimeOffset Start)
{
    public void Handle(IShiftStore shifts) => shifts.Reschedule(ShiftId, Start);
}

public interface IShiftStore { void Reschedule(Guid id, DateTimeOffset start); }
```

Choose a different declaration only when needed:

- `[Roles("dispatcher", "supervisor")]` or `[Authorize(Roles = "dispatcher,supervisor")]`: either role suffices. To require **both** roles, stack one `[Authorize(Roles = "dispatcher")]` and one `[Authorize(Roles = "supervisor")]` on the same target: every authorization attribute on a declaration must pass. Do not repeat `[Roles]` on one target; write the second requirement as `[Authorize(Roles = ...)]`.
- Declare roles your application owns as types: `public class Dispatcher : Role;` (the summary is its description; `[Role(Name = "dispatcher")]` pins the claim value when the role already exists; `[Carries<Supervisor>]` or `[Carries("cratis-identity:access-administrator")]` names roles a holder also holds; `[Role(OperatorOnly = true)]` limits who may assign it). Require it with `[Roles<Dispatcher>]` or `[Roles<Dispatcher, Supervisor>]` (any one of up to three): the same check as `[Roles("dispatcher")]` with a compile-checked name. `[DeclareRole]` and string `[Roles]` keep working. Mark a role for the organization that owns the solution with `[SystemOwnerRole]`, or `[assembly: DeclareSystemOwnerRole("Support", OperatorOnly = true)]`: it is surfaced and assignable only in the system owner tenant. The string forms are `[assembly: DeclareRole("Maintainer", Description = "Runs the workspace", Carries = ["cratis-identity:access-administrator"], OperatorOnly = false)]` (repeatable, on an assembly with commands or queries or the entry assembly) and `AddCratisArc(configureBuilder: arc => arc.Authorization.DeclareRole(new RoleDeclaration("Maintainer", "Runs the workspace", ["cratis-identity:access-administrator"])))`. The same role declared twice must say the same, or startup fails with `InvalidAuthorizationConfiguration`; so does a role that carries itself or has a blank name. The roles and what each operation requires are at `GET /.cratis/authorization` and in `IAuthorizationManifest.Current` (a role named only in `[Roles]` appears with an empty description). That endpoint is anonymous in Development and otherwise authenticated, with `Cratis:Arc:Introspection:Roles` when set.
- `[Authorize(Policy = "owns-shift")]`: evaluate the registered decision below. `[Authorize(AuthenticationSchemes = "StaffBearer")]` selects a registered ASP.NET Core scheme instead of trusting the default identity; comma-separate multiple schemes.
- `[Roles("payroll")]` on a query method **replaces** the read-model authorization declaration; repeat any restrictions that should still apply. `[AllowAnonymous]` explicitly opens a method or type; do not combine it with a restriction on the same target: that fails with `AmbiguousAuthorizationLevel`. Independent filters still run.
- `[RequiresScope("shift:change")]` adds a ceiling, **not** sign-in: combine with ordinary authorization. For every verified caller identity, all required scopes must match exactly (ordinal); type and method scopes accumulate. An ordinary principal without a verified capability identity is not restricted by this ceiling.
- `[Cratis.Arc.Identity.Approvals.RequiresApproval]` marks a command (inherited by derived types) as needing approval after authorization and validation. Without an installed approval package, execute and validate are refused as unauthorized (403) and neither `Provide` nor `Handle` runs; custom pipelines and controller actions always refuse marked commands. An application cannot supply the approval flow itself.
- On ASP.NET Core, `Microsoft.AspNetCore.Authorization.AuthorizeAttribute` and `AllowAnonymousAttribute` on a model-bound operation are honoured too: authentication, roles, policies and schemes. Prefer Arc's attributes; the standalone Core host ignores the Microsoft ones.

Exercise the actual pipeline with no credential, a wrong role and the required role. An Arc refusal returns a `CommandResult` or `QueryResult` with `IsAuthorized` false (HTTP 403 for an unauthorized command result) and `AuthorizationFailureReason`, a `string` that is empty unless the refusal supplied a reason; report that reason rather than inventing one. Host middleware may challenge earlier. Verify no protected rows or effects on refusal.

## Register a policy or fallback

Register `builder.Services.AddArcAuthorizationPolicy<OwnsShift>("owns-shift");` before host startup. The scoped policy reads authoritative data, not an owner supplied by the command. Inject an application store scoped to the correct tenant:

```csharp
public sealed class OwnsShift(IShiftStore shifts) : StateAwareAuthorizationPolicy<Shift>
{
    protected override object? GetKey(AuthorizationPolicyContext context) =>
        context.Resource is CommandContext { Command: ChangeShift change } ? change.ShiftId : null;
    protected override ValueTask<Shift?> Read(object key, CancellationToken cancellationToken) =>
        shifts.Find((Guid)key, cancellationToken);
    protected override bool Decide(ClaimsPrincipal principal, Shift shift) =>
        principal.FindFirst("sub")?.Value is string subject && subject == shift.Owner;
}
```

`GetKey`, `Read` and `Decide` fail closed: override `OnDenied(context, reason, exception)` for diagnostics (`NoKey`, `ReadFailed`, `NotFound`, `Rejected`); requested read cancellation propagates. Admission alone cannot protect against concurrent changes before a write.

For a decision without a keyed read, implement `IAuthorizationPolicy.IsAuthorized(AuthorizationPolicyContext context, CancellationToken cancellationToken)` returning `ValueTask<bool>`, e.g. `ValueTask.FromResult(context.Principal.HasClaim("training", "dispatch"))`. `Target` identifies the type or query method; `Resource` is the executing `CommandContext` or `QueryContext`. `ReceivedAt` is fixed for this operation. Use `ValuesAs<ShiftFacts>()` for typed provided values, `ProvidedValues` for the container or `Values` for dynamic lookup. Keep providers, execution-scope setup and policy evaluation free of irreversible effects. For an authorization refusal decided inside a command, return `AuthorizationResult.Failure("Shift access denied")` before effects; do not use a validation error for lack of permission.

**Require a group.** Arc has no group attribute; a group reaches the principal as a `groups` claim, so register a policy that checks it under a name and declare that name with `[Authorize(Policy = "...")]`, as in the `owns-shift` example. The group name is illustrative:

```csharp
public class FinanceTeamAdmission : IAuthorizationPolicy
{
    public ValueTask<bool> IsAuthorized(AuthorizationPolicyContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(context.Principal.HasClaim("groups", "FinanceTeam"));
}
```

A signed-in caller without that claim fails the policy (`IsAuthorized` returns false) and receives HTTP 403, not an input error. If every caller is refused, check that the sign-in source forwards the `groups` claim and that the group value matches exactly: the value is compared case-sensitively (the claim type `groups` is the name the sign-in source forwards).

**Rules about when a request arrived** (office hours, a cut-off, weekdays). Default: decide on `context.ReceivedAt`.

```csharp
public class WeekdayAdmission : IAuthorizationPolicy
{
    public ValueTask<bool> IsAuthorized(AuthorizationPolicyContext context, CancellationToken cancellationToken)
    {
        if (context.ReceivedAt == default) return ValueTask.FromResult(false);   // no receipt: deny
        var weekday = context.ReceivedAt.UtcDateTime.DayOfWeek;
        return ValueTask.FromResult(weekday != DayOfWeek.Saturday && weekday != DayOfWeek.Sunday);
    }
}
```

- `ReceivedAt` is a `DateTimeOffset`, equal to `Resource.ReceivedAt`. It stays the same when evaluation is delayed or repeated, so a slow lookup cannot move a request across a boundary.
- It is the moment Arc received the operation, taken before binding at a model-bound endpoint. It is not network arrival time. In an MVC controller it is taken after MVC binding.
- Each hub subscribe operation gets its own receipt, not the connection's. The policy admits that new subscription only; it never ends a stream that is already open. Use a delivery guard for that.
- A context built by hand has a default `ReceivedAt`. Deny it, as above.
- In a spec set `ReceivedAt` on the context. In a host-level test register a controllable `TimeProvider`; it takes precedence over Arc's whether registered before or after `AddCratisArcCore()`.
- Avoid `DateTimeOffset.UtcNow` or `TimeProvider.GetUtcNow()` inside the policy, above all after an `await`, and keeping the receipt as per-user state.

Policies normally require sign-in. Only for intentional guest evaluation, pass `evaluatesAnonymous: true` in the registration. For a native ASP.NET policy register it with the host and opt in separately with `builder.Services.AddArcAnonymousAspNetAuthorizationPolicy("guest-preview");`. Every stacked requirement must be an opted-in policy without roles or schemes; the policy still decides. Unknown or duplicate policy names are configuration errors.

On ASP.NET Core a policy registered with the host, e.g. `builder.Services.AddAuthorizationBuilder().AddPolicy("owns-shift", policy => policy.RequireClaim("training", "dispatch"));`, is evaluated for the same `Policy` name. Its handlers receive Arc's `CommandContext` or `QueryContext` as the resource, not an MVC resource. Register a name either with Arc or with ASP.NET Core, never both: a name found in both or in neither is a configuration error.

Do not decide access by calling the synchronous `IAuthorizationEvaluator.IsAuthorized(...)` yourself: on its own it checks only the scope ceiling, sign-in and roles, and for a declaration with a policy or scheme it throws `AsynchronousAuthorizationRequired` unless the pipeline has already evaluated that same declaration for the current request. Execute through the command or query pipeline.

For a baseline on undeclared operations, implement the convention-discovered fallback:

```csharp
public sealed class StaffBaseline : IFallbackAuthorizationEvaluator
{
    public IEnumerable<AuthorizationRequirement> GetAuthorizationRequirements(Type type) =>
        [AuthorizationRequirement.FromRoles("staff")];
    public IEnumerable<AuthorizationRequirement> GetAuthorizationRequirements(MethodInfo method) => [];
}
```

The type overload covers commands; query methods combine type and method fallbacks from all evaluators only when neither member declares access. For custom declaration attributes use `IAuthorizationAttributeEvaluator`, not a fallback. Protect direct MVC routes separately, e.g. `builder.Services.AddAuthorization(o => o.FallbackPolicy = o.DefaultPolicy);` for sign-in on endpoints without a declaration.

## Custom authorization filter

For a rule that attributes and policies cannot declare, or one shared by many operations, write a filter class. Arc discovers it; there is no registration call.

- Commands: implement `IAuthorizationCommandFilter` (an `ICommandFilter` that runs before validation and ordinary filters). `Task<CommandResult> OnExecution(CommandContext context)` returns `CommandResult.Unauthorized(context.CorrelationId, "reason")` to deny and `CommandResult.Success(context.CorrelationId)` to pass.
- Queries: implement `IAuthorizationQueryFilter`. `Task<QueryResult> OnPerform(QueryContext context)` returns `QueryResult.Unauthorized(context.CorrelationId, "reason")` or `QueryResult.Success(context.CorrelationId)`.

A filter returns Arc's `CommandResult` or `QueryResult`, not an `AuthorizationResult`; that type is what a command's `Handle` returns for a refusal it decides itself. See [Filter, row and delivery examples](csharp-query-security.md) for complete filters, row narrowing and live-delivery guards.

## Delegated (on-behalf) sessions

In an on-behalf session the current principal is the represented user. `[Authorize]`, `[Roles]` and policies evaluate only that user; the actor's roles never count and are never merged into the user's. When a rule concerns the person acting, for example only staff with a given role may act for someone, check the actor explicitly in a policy or authorization filter. `principal.GetActor()` (`Cratis.Arc.Identity`) returns the acting `ClaimsIdentity`, or `null` outside a delegated session; `principal.IsActedOnBehalfOf()` tests for one. The actor's roles are `ClaimTypes.Role` claims:

```csharp
public sealed class ActingStaffOnly : IAuthorizationPolicy
{
    public ValueTask<bool> IsAuthorized(AuthorizationPolicyContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(context.Principal.GetActor() is { } actor && actor.HasClaim(ClaimTypes.Role, "support"));
}
```

This denies when there is no actor; allow `!context.Principal.IsActedOnBehalfOf()` explicitly if the operation is also open to users acting for themselves. Never copy actor roles onto the principal or read the raw on-behalf headers. With the Chronicle integration, events already record the actor as `causedBy` on behalf of the represented user, so events need no acted-by property for attribution.

## Common mistakes

- Importing both `Cratis.Arc.Authorization` and `Microsoft.AspNetCore.Authorization` in one file makes `[Authorize]` and `[AllowAnonymous]` ambiguous. Import only Arc's namespace in command and query files.
- Expecting stacked attributes to mean "any of": roles inside one attribute are alternatives, separate attributes must all pass. Listing two roles in one attribute never means "both".
- Assuming a query method's own declaration adds to the read model's: it replaces it.
- Reporting a denial as a validation error or an exception. Return an unauthorized result from a filter, or `AuthorizationResult.Failure(...)` from the command.
- Testing the handler directly. Neither attributes nor filters run outside the pipeline.

## Trusted background work

Outside HTTP use the injected `ISystemExecution` for a bounded scope: `using (systemExecution.AsSystem("dispatcher")) { var result = await pipeline.Execute(command); /* inspect result */ }`. With no roles the actor satisfies sign-in only. Use `As(trustedPrincipal)` for an explicit server-selected identity. Await inside the scope so disposal restores the previous actor. The system actor is authenticated with `SystemPrincipal.AuthenticationType` (`"System"`) and `SystemPrincipal.Subject` (`"[System]"`), which is what audit trails show. The scoped principal is used only when there is no HTTP request, so it cannot elevate an HTTP caller. The same principal is authorized, so it must hold at least one role from each role-restricted attribute on the command. Keep the scope as narrow as the work. Do not take roles from request or event payloads. In the Chronicle integration put `[Cratis.Arc.Chronicle.Reactors.ExecuteCommandsAsSystem("dispatcher")]` on a reactor class for its **returned** commands only; separately invoked commands need their own principal.

### Who is recorded as the cause

With the Chronicle integration, events record who caused them as `causedBy`:

- **Inside an HTTP request:** `AsSystem` and `As` change nothing; the cause is resolved as for any other request. A verified caller credential is recorded as the caller, or, when the credential carries an actor, as that actor with the verified caller as its `OnBehalfOf`. A principal with an actor is recorded as described below, and anything else as the identity Chronicle resolves for the request. A Chronicle identity that code set explicitly wins over the first two.
- **`As(principal)` outside HTTP:** the principal becomes the cause only when the identity that would otherwise be recorded has the System subject. It then takes that identity's place and keeps its `OnBehalfOf` chain after it, which is how a reactor keeps the triggering event's chain. Any other identity, such as one set explicitly, stays the cause.
- **Claim mapping:** `sub` becomes the subject, `name` the name and `preferred_username` the user name, with `Identity.Name` as the fallback for the last two. Give the principal's `ClaimsIdentity` an authentication type; an unauthenticated principal leaves the recorded identity unchanged.
- **A principal with an actor** (acting on behalf of someone): the actor is recorded as the cause with the represented user as its `OnBehalfOf`, when both carry a subject, name or user name; otherwise only the one that does is recorded. Inside an HTTP request this applies unless code has set a Chronicle identity explicitly or the caller is a verified caller credential, which follows its own rule above and still records its actor as the cause.

## Not supported in this SDK

- **Named scheme selection in standalone Core:** use the ASP.NET Core integration and a registered scheme. If selection changes identity, use mapped HTTP or hub dispatch instead of a direct query call with a pre-resolved provider.
- **Resource-free opt-in for Core policies:** an unbindable command has no resource. Model-bound execute and validate still check authentication, roles, schemes and fallback requirements before reporting the binding error, but skip Core policies and authorization command filters. On ASP.NET Core a custom `sealed class StaffRequirement : IResourceFreeRequirement { }` promises **all** its handlers need only the principal. Built-in authentication, role, claim and name requirements qualify; assertions do not. Unless every requirement in the policy set qualifies, Arc skips the entire policy set on binding failure. Test the bound operation separately.
- **Automatic revocation on an open subscription:** add a delivery guard; never rely on handshake roles refreshing.
