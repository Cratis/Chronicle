<!-- cratis-ai-managed: skills/cratis-arc-identity-and-tenancy-kotlin/references/kotlin.md -->
# Kotlin: identity and tenancy in Arc

## Contents

- Packages and registration
- Authentication handlers
- Authorization declarations and policies
- Identity details
- Tenant resolution and access
- Ambient tenant scope
- Development users and tenants
- Trusted platform identity
- Testing
- Not supported in this SDK

## Packages and registration

Everything here is registered as a Spring bean in an Arc Spring Boot application; Arc discovers the beans by type. Names in the examples are illustrative.

| Package | Types |
| --- | --- |
| `io.cratis.arc.authentication` | `AuthenticationHandler`, `AuthenticationRequestContext`, `AuthenticationResult`, `AuthenticationFailureReason`, `AuthenticationOutcome`, `Authentication` |
| `io.cratis.arc.authorization` | `ArcPrincipal`, `Authorize`, `Roles`, `AllowAnonymous`, `AuthorizationPolicy`, `AuthorizationResult` |
| `io.cratis.arc.identity` | `IdentityDetailsProvider`, `IdentityProviderContext`, `IdentityDetails`, `IdentityClaim`, `User`, `UsersProvider`, `UsersProviderAggregator` |
| `io.cratis.arc.tenancy` | `TenantId`, `TenantName`, `Tenant`, `TenantIdResolver`, `TenantResolutionContext`, `TenancyOptions`, the standard resolvers, `withTenant`, `currentTenant`, `currentTenantOrNotSet`, `TenantCoroutineContext`, `TenantsProvider`, `TenantsProviderAggregator` |
| `io.cratis.arc.springboot` | `TenantAccessEvaluator`, `ArcPlatformIdentityTrust`, `ArcPlatformAuthenticationFilter` |
| `io.cratis.arc.commands`, `io.cratis.arc.queries` | `CommandContext`, `QueryContext` |

## Authentication handlers

Register a handler only when Spring Security does not already authenticate the credential. Handlers run in Spring `@Order`; the first success or failure ends the chain.

```kotlin
@Bean
@Order(10)
fun deviceKeyAuthentication(devices: DeviceKeys): AuthenticationHandler = AuthenticationHandler { context ->
    val key = context.header("X-Device-Key") ?: return@AuthenticationHandler AuthenticationResult.ANONYMOUS
    val device = devices.verify(key)
        ?: return@AuthenticationHandler AuthenticationResult.failed(AuthenticationFailureReason.of("unknown-device-key"))
    AuthenticationResult.succeeded(
        ArcPrincipal(
            name = device.label,
            isAuthenticated = true,
            roles = setOf("device"),
            id = device.id,
            claims = listOf(IdentityClaim("tenant_id", device.tenant)),
            authenticationScheme = "DeviceKey"
        )
    )
}
```

Once any handler exists, protected operations accept only the principal the chain returns; a caller Spring Security (or the platform bridge) already authenticated gets 401 if every handler declines. When those callers must keep working, accept the host principal in a last handler, after the custom one, so a presented but rejected custom credential still fails:

```kotlin
@Bean
@Order(100)
fun hostAuthentication(): AuthenticationHandler = AuthenticationHandler { context ->
    if (context.principal.isAuthenticated) AuthenticationResult.succeeded(context.principal)
    else AuthenticationResult.ANONYMOUS
}
```

- On an operation declared anonymous a failed result does not stop the request, and it does not clear the host identity: the operation runs with the principal Spring Security captured, or anonymously when there is none. Test host-only, custom-only and rejected submissions on both protected and anonymous operations.
- `context.header(name)` returns the first value and `context.headerValues(name)` all values; lookups ignore case. `context.cookies` never contains the identity cache cookie.
- `context.principal` is the principal the host already captured. `context.tenant` is the raw value of the configured tenant header only; it has not been checked for access, so never treat it as membership.
- `AuthenticationResult.failed` also accepts a list of reasons. Reasons stay server-side; the caller gets a generic 401.
- `ArcPrincipal.id` falls back to the name, then to `unknown`. `isInRole(role)` tests one role.
- `result.outcome` gives a sealed `AuthenticationOutcome` (`Authenticated`, `Failed`, `Anonymous`) for exhaustive `when` in tests.
- Once any handler is registered, the command and query metadata routes, the development user and tenant routes and the identity-details schema route stay anonymous in Arc's own layer.
- Supplying your own `Authentication` bean replaces the whole ordered chain. Do it only when the application owns every credential decision.

## Authorization declarations and policies

Declare requirements on the command or read-model class, or on the operation (`handle` or the query function). An operation that declares anything replaces the class default entirely.

```kotlin
@Command
@Authorize(policy = "activeSubscription", schemes = ["DeviceKey", "Bearer"])
@Roles("operator", "supervisor")
class RecalibrateSensor(val sensorId: String) {
    fun handle() { /* ... */ }
}

@ReadModel
@Authorize
data class StatusBanner(val message: String) {
    companion object {
        @JvmStatic
        @AllowAnonymous
        fun current(): StatusBanner = StatusBanner("All systems nominal")
    }
}
```

- An operation without any declaration already requires an authenticated caller; mark public operations `@AllowAnonymous`.
- `@Authorize` alone requires an authenticated caller. `policy`, `roles` and `schemes` add checks, and all declared checks must pass; within roles or schemes one match is enough. Schemes compare without regard to case.
- `@Roles` is repeatable on one target and the lists combine.
- `@AllowAnonymous` together with `@Authorize` or `@Roles` on the same class or the same operation stops code generation, as does declaring `@AllowAnonymous` on both a class and its operation.

A named policy is a bean whose name is the policy name:

```kotlin
@Bean("activeSubscription")
fun activeSubscription(): AuthorizationPolicy = AuthorizationPolicy { principal ->
    if (principal.claims.any { it.type == "subscription" && it.value == "active" }) {
        AuthorizationResult.success()
    } else {
        AuthorizationResult.failure("An active subscription is required.")
    }
}
```

A policy named in `@Authorize` but not registered denies. A command denial returns 403 with the policy's reason (or Arc's built-in message) in the result's `authorizationFailureReason`, so keep secrets and internals out of it; a query denial carries no reason. Validators, filters and execution scopes read the caller from `principal` on the command or query context.

## Identity details

Register exactly one provider to enable `GET /.cratis/me`. Keep the details tenant-independent.

```kotlin
// Top level in its own file: public, concrete, no type parameters.
data class WorkspaceIdentity(val displayName: String, val locale: String)

@Bean
fun identityDetails(profiles: UserProfiles): IdentityDetailsProvider<WorkspaceIdentity> =
    object : IdentityDetailsProvider<WorkspaceIdentity> {
        override val detailsType = WorkspaceIdentity::class.java

        override suspend fun provide(context: IdentityProviderContext): IdentityDetails<WorkspaceIdentity> {
            val profile = profiles.find(context.id)
            return IdentityDetails(
                isUserAuthorized = profile != null,
                details = WorkspaceIdentity(profile?.displayName ?: context.name, profile?.locale ?: "en")
            )
        }
    }
```

- `context.claims` holds the principal's claims in order; the resolved tenant is appended under the configured claim type only when that exact claim is absent. With memberships for two tenants, the first `tenant_id` claim is the same whichever tenant the request selected, so never derive the tenant here. Serve tenant-specific permissions from an authorized query that reads `tenantId` from a `QueryContext` parameter.
- Returning `isUserAuthorized = false` yields 403 and no cache cookie. The response carries `id`, `name`, `isAuthenticated`, `isAuthorized`, `roles` (merged with display-only roles from `IdentityDetails(authorized, details, roles)`, never used for authorization) and `details`, plus `rehearsal` and `switching` when rehearsal switching is configured.
- KSP exports the details type from a public provider class or the declared return type of a public function, here the `@Bean` factory; it does not inspect the object body. Keep the factory and its class public (not `internal` or `private`); a non-public factory is skipped and the generated client lacks the type. When no public declaration exposes it, annotate the details class with `@ExportedType` (`io.cratis.arc.artifacts`).
- `ARCKSP0307` fails the build when the bound details type is `Any`, a star projection, a type parameter, nullable, generic, nested, non-public, not a concrete class (interface, enum, object, abstract or sealed), a `kotlin.`/`java.` type, or has an unsupported property graph. Bind a concrete public top-level class and fix its graph; do not rely on runtime erasure.

## Tenant resolution and access

Choose strategies in configuration; no code is needed for the standard ones.

```properties
cratis.arc.tenancy.resolvers=header
cratis.arc.tenancy.required=true
```

Replace the default access check with an explicit membership decision. It runs for every request that resolved a tenant, including anonymous operations.

```kotlin
@Bean
fun tenantAccess(): TenantAccessEvaluator = TenantAccessEvaluator { tenantId, context ->
    val principal = context.principal
    principal?.isAuthenticated == true &&
        principal.claims.any { it.type == "tenant_id" && it.value == tenantId.value() }
}
```

`context.principal` is the authenticated principal, including one produced by an authentication handler. A custom evaluator also decides for fixed and development selection; the built-in exemption no longer applies.

Write a resolver only when the standard strategies cannot express the mapping. A `TenantIdResolver` bean replaces the configured strategies; compose it with standard resolvers through `CompositeTenantIdResolver`, which takes the first nonblank result in list order.

```kotlin
@Bean
fun tenantIdResolver(domains: CustomDomains): TenantIdResolver = CompositeTenantIdResolver(
    listOf(
        TenantIdResolver { context -> context.host?.let(domains::tenantFor)?.let(TenantId::of) },
        HeaderTenantIdResolver()
    )
)
```

- The context offers `header(name)` (case-insensitive), `queryParameter(name)` (exact name, first value), `host`, `claim(type)` (first nonblank value from explicit then principal claims), `claims` and `principal`. Return `null` to decline.
- Standard resolver classes: `HeaderTenantIdResolver`, `QueryStringTenantIdResolver` (or its identical short alias `QueryTenantIdResolver`), `ClaimTenantIdResolver`, `SubdomainTenantIdResolver`, `FixedTenantIdResolver`, `DevelopmentTenantIdResolver`. Each takes a `TenancyOptions` (`headerName`, `queryParameterName`, `claimType`, `baseDomain`, `fixedTenantId`). The subdomain resolver throws `InvalidTenantBaseDomainException` for a base domain with fewer than two valid labels or an address literal.
- Pair a custom resolver with your own access evaluator; the default evaluator reasons about the configured strategies.
- `TenantId` wraps a string: `TenantId.of(value)`, `value()`, and the well-known `TenantId.NOT_SET`, `TenantId.DEFAULT` and `TenantId.DEVELOPMENT`; `isDefault` is true for the first two.
- The resolved tenant reaches validators, filters and execution scopes as `tenantId` (a `String?`, `null` when unresolved) on `CommandContext` or `QueryContext`. A query operation can declare a `QueryContext` parameter to read it. A command `handle` method cannot receive the command context; route tenant-aware command storage through the Spring Data integration's contextual resolvers (see `cratis-arc-spring-data-kotlin`). Arc does not install an ambient tenant scope around any handler.

## Ambient tenant scope

```kotlin
suspend fun rebuildSummaries(tenantId: TenantId, summaries: SummaryStore) {
    withTenant(tenantId) {
        withContext(Dispatchers.IO) {
            summaries.rebuildFor(currentTenant() ?: error("No tenant in scope"))
        }
    }
}
```

- `withTenant` scopes the tenant to the block and its child coroutines; a nested call shadows the outer tenant and the outer value returns when the inner block ends.
- The tenant is carried by the `TenantCoroutineContext(tenantId)` context element (key `TenantCoroutineContext`). Add it directly when you create a scope or launch background work, for example `CoroutineScope(Dispatchers.IO + TenantCoroutineContext(tenantId))`; `withTenant` and `currentTenant()` use the same element.
- `currentTenant()` returns `null` outside any scope; `currentTenantOrNotSet()` returns `TenantId.NOT_SET` instead. Prefer the nullable form and fail explicitly when a tenant is required.
- From blocking, non-coroutine code use `TenantContextBridge.withTenant(tenantId, Callable { ... })` (or `Runnable { ... }` for no result) and `TenantContextBridge.currentTenant()`; name the interface, because both overloads accept a lambda. The bridge blocks the calling thread; never call it inside a coroutine, which includes every command and query handler.

## Development users and tenants

```kotlin
@Bean
fun developmentTenants() = TenantsProvider {
    listOf(Tenant(TenantId.of("northwind"), TenantName("Northwind Clinic")))
}

@Bean
fun developmentUsers() = UsersProvider {
    listOf(User(ArcPrincipal(name = "sam@example.test", isAuthenticated = true, roles = setOf("operator"))))
}
```

`GET /.cratis/tenants` and `GET /.cratis/users` return the aggregated lists, or an empty array without providers. Several providers aggregate in `@Order`, coroutine providers ahead of Java `AsyncTenantsProvider`/`AsyncUsersProvider` beans, and the first entry per tenant id or principal id wins. `User` takes optional `details`.

To read the composed roster in a test or tool, build `TenantsProviderAggregator(providers)` or `UsersProviderAggregator(providers)` (first entry per id wins) and call suspending `provide()`; `provideAsync(scope)` and `provideBlocking()` serve Java and blocking callers. Wrap an `AsyncTenantsProvider` or `AsyncUsersProvider` with `asTenantsProvider()`/`asUsersProvider()` to include it. Arc's own layer leaves both routes anonymous, so keep these beans out of production configurations or restrict the paths at ingress.

## Trusted platform identity

After the ingress guarantees in the skill hold, set `cratis.arc.platform-identity.enabled=true` and supply the trust decision:

```kotlin
@Bean
fun platformTrust(ingress: VerifiedIngress): ArcPlatformIdentityTrust =
    ArcPlatformIdentityTrust { request -> ingress.isVerifiedPeer(request) }
```

With an application-owned security chain, add the provided filter yourself:

```kotlin
@Bean
fun applicationChain(http: HttpSecurity, filter: ArcPlatformAuthenticationFilter): SecurityFilterChain {
    http.addFilterBefore(filter, AnonymousAuthenticationFilter::class.java)
    http.authorizeHttpRequests { rules -> rules.anyRequest().authenticated() }
    http.exceptionHandling { errors ->
        errors.authenticationEntryPoint { _, response, _ -> response.status = 401 }
    }
    return http.build()
}
```

Accepted submissions surface in Arc with the authentication scheme `MicrosoftIdentityPlatform` and unprefixed roles. Keep the `arcPlatformAuthenticationFilterRegistration` bean in place. Replacing the bean named `arcPlatformAuthenticationConverter` makes the application responsible for equivalent validation.

## Testing

Operation scenarios from `io.cratis.arc.testing` can select the tenant through a resolver (scenario setup is in `cratis-arc-testing-kotlin`):

```kotlin
val result = CommandScenario(module, RegisterDevice::class.java)
    .withTenantResolution(
        HeaderTenantIdResolver(),
        TenantResolutionContext(headers = mapOf("x-cratis-tenant-id" to "northwind"))
    )
    .execute(RegisterDevice("Lobby kiosk"))
```

- `QueryScenario` and `ObservableQueryScenario` offer the same `withTenantResolution`, plus `withTenant(id)` and `withPrincipal(principal)`. An optional third argument overrides the tenant namespace.
- `withTenantResolution` only calls the resolver. `tenancy.required`, the claim constraint and your `TenantAccessEvaluator` do not run, so a scenario never proves membership denial.
- Prove membership denial, the 400 for a missing required tenant, authentication handlers and platform ingress with a `@SpringBootTest(webEnvironment = WebEnvironment.RANDOM_PORT)` test that sends real HTTP requests.

## Not supported in this SDK

- Automatic ambient tenant scope around command and query handlers — in a query, wrap tenant-aware work in `withTenant` with the tenant from a `QueryContext` parameter; for commands, use the Spring Data integration's contextual resolvers.
- Per-request tenant resolution for background work — pass a `TenantId` explicitly and open a scope.
