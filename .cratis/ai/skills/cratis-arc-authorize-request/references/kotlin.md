<!-- cratis-ai-managed: skills/cratis-arc-authorize-request/references/kotlin.md -->
# Authorize Arc requests in Kotlin

Use Arc's KSP-generated command handlers and query performers and run them through the Arc pipeline. Spring Boot auto-configures `CommandAuthorizationFilter` and `QueryAuthorizationFilter`; include them when assembling the pipelines yourself. Authenticate requests at the host. The Spring `ArcPrincipalFactory` captures the request identity before execution; Spring Security authorities lose the `ROLE_` prefix, and declared roles can also be resolved by servlet role checks. Supply a trusted factory if the default does not expose the roles, claims or scheme your rule needs. `IdentityDetailsProvider` enriches client identity details, not authorization.

## Declare admission

Names are illustrative. For sign-in alone, put `@Authorize` on the command. With the built-in evaluator, even **empty authorization metadata requires authentication**: omission does not make an operation public. To restrict a shift query further:

```kotlin
import io.cratis.arc.artifacts.ReadModel
import io.cratis.arc.authorization.*

@ReadModel
@Roles("Dispatcher", "Supervisor")
data class Shift(val label: String) {
    companion object {
        @JvmStatic fun internalShift() = Shift("On call")

        @JvmStatic @AllowAnonymous fun publicShift() = Shift("Reception")

        @JvmStatic
        @Authorize(policy = "onDuty", roles = ["Supervisor"], schemes = ["staff-sso"])
        fun escalationShift() = Shift("Escalation")
    }
}
```

`internalShift` inherits the class rule. A declaration on a query function or command `handle` **replaces** class authorization wholesale. KSP rejects `@AllowAnonymous` together with restrictions on the same declaration, or anonymous on both class and operation. Anonymous bypasses the built-in check, not other filters or host security.

After sign-in, policy, roles and schemes must each pass if specified. Repeated `@Roles` and `@Authorize(roles = …)` combine into **one** any-of set (case-sensitive). Roles and schemes also accept comma-separated entries; whitespace is trimmed. `*` and `**` are reserved role names, not wildcards: requiring one fails handler registration, and `ArcPrincipal` drops them from its roles. For any signed-in caller use `@Authorize` alone. Schemes match `ArcPrincipal.authenticationScheme` case-insensitively; an absent scheme cannot match. A declaration does not install an authenticator.

Declare roles your application owns as classes: `@Component class Dispatcher : Role("Dispatches shifts", carries = listOf(Supervisor::class), operatorOnly = false)` (the simple name is the claim value; `@RoleName("dispatcher")` pins it) and write `@Roles(types = [Dispatcher::class])`; names and types mix in one declaration. KSP reads the class names, so the generated metadata is unchanged. The roles and what each operation requires are at `GET /.cratis/authorization`, open in Development and signed-in elsewhere. Mark a role class with `@SystemOwnerRole` when the role belongs to the organization that owns the solution. It is surfaced and assignable only in the system owner tenant. It grants the role to nobody, and it is not the same as `operatorOnly`.

In a Spring configuration register the policy by its exact bean name:

```kotlin
@Bean fun onDuty() = AuthorizationPolicy { caller ->
    if (caller.claims.any { it.type == "duty" && it.value == "active" }) AuthorizationResult.success()
    else AuthorizationResult.failure("Active duty required")
}
```

`AuthorizationPolicy.evaluate` is suspending and receives only the principal. Without Spring, `ConcurrentAuthorizationPolicyRegistry().apply { register("onDuty", policy) }` supplies the registry for `AuthorizationEvaluator`; `find("onDuty")` returns null if absent. Blank registration names and duplicates are rejected; a missing declared policy denies access.

## Decisions that need the operation

Register an `AuthorizationCommandFilter` or `AuthorizationQueryFilter` bean for a rule shared across operations or dependent on the actual resource. These markers run before ordinary filters. Scope the rule explicitly and return an unauthorized result rather than a validation error. For example, with application-owned `ShiftAccess` and `ReleaseShift`:

```kotlin
class ReleaseGate(private val access: ShiftAccess) : AuthorizationCommandFilter {
    override suspend fun execute(context: CommandContext): CommandResult<*> {
        val release = context.command as? ReleaseShift ?: return CommandResult.success(context.correlationId)
        val caller = context.principal
        return if (caller.isAuthenticated && access.canRelease(caller.id, context.tenantId, release.shiftId))
            CommandResult.success(context.correlationId)
        else CommandResult.unauthorized(context.correlationId, "Release denied")
    }
}
```

Make `canRelease` deny when the authoritative record or key is missing or unreadable. For a query, match `context.queryName`, use `context.request.arguments` as lookup keys and return `QueryResult.unauthorized<Any?>(context.correlationId)` or `QueryResult.success<Any?>(context.correlationId)`. Exercise both pipelines with allowed, anonymous and wrong-role principals; verify denial before any data or effect.

## Recheck live delivery

Register a `GuardObservableQueryEmission` bean (from `io.cratis.arc.queries`) for a current-access lookup. For example, `access.currentlyPermitted` below returns a `CompletionStage<Boolean>` and reads current grants for the protected query:

```kotlin
@Bean fun shiftGuard(access: ShiftAccess) = GuardObservableQueryEmission { emission ->
    if (emission.queryName.value != access.protectedQueryName)
        CompletableFuture.completedFuture(ObservableQueryEmissionVerdict.ALLOW)
    else access.currentlyPermitted(emission.principal.id, emission.tenantId, emission.arguments)
        .thenApply { permitted -> if (permitted) ObservableQueryEmissionVerdict.ALLOW
            else ObservableQueryEmissionVerdict.DENY_AND_TERMINATE }
}
```

Use `BlockingObservableQueryEmissionGuard { … }` for a synchronous verdict. Guards run even on the first emission (`isFirstEmission`); `SUPPRESS` skips only this emission. The most restrictive verdict wins; denial terminates and guard failures fail closed. Admission alone does not revalidate the subscription. Test by revoking access between two emissions.

## Trusted command execution

A trusted worker passes an explicit principal: `pipeline.execute(command, CommandExecutionOptions(correlationId, workerPrincipal, resolver))`. Do not manufacture roles for a web request. With Chronicle, put `@ExecuteCommandsAsSystem("Dispatcher")` (`io.cratis.arc.chronicle`) on the reactor class and pass returned commands to `ChronicleCommandSideEffectHandler.execute(value, reactorType, eventContext)`. Without the annotation that path uses the event's causing identity with no roles; the annotation grants only its declared roles, not privileges for independent calls.

## Not supported in this SDK

- Configurable undeclared-operation fallback and guest-evaluating named policies: declare requirements explicitly. For conditional guest access use `@AllowAnonymous` plus an independent fail-closed authorization filter.
- Resource-bearing named policies, receipt-time policy context and resource-free binding-failure opt-in: check bound resources in a filter; perform credential checks at the host even if binding fails. Capture trusted receipt time at ingress if needed.
- Built-in keyed recorded-state policy or state-aware guard helpers: inject the state reader into the filter or emission guard and deny on lookup failure.
- Authorization row-narrowing declaration: constrain the underlying query by authoritative access before counting, sorting and paging.
- Capability-credential scope ceiling: require exact scopes at a verifying host boundary in addition to Arc admission; a role alone is not a scope.
- Approval handoff: route to an approval-capable service or workflow before executing; sign-in or a policy pass is not approval.
