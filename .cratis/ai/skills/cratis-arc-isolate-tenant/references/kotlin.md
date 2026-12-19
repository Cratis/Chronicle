<!-- cratis-ai-managed: skills/cratis-arc-isolate-tenant/references/kotlin.md -->
# Isolate a tenant in Kotlin

This reference is the Kotlin isolation checklist. When installed, `cratis-arc-identity-and-tenancy-kotlin` owns authentication, identity and tenant-resolution setup, and `cratis-arc-spring-data-kotlin` owns tenant-routed Spring Data stores.

## Admit a named tenant before dispatch

Use `io.cratis:arc-spring-boot-starter` on the Spring servlet host. Configure authentication to supply a verified Arc principal. On a tenant-only host set `cratis.arc.tenancy.required=true`: by default resolution is optional, and an unresolved request skips the evaluator. Required selection rejects absence (400), not a resolved default sentinel. Keep the header selector when callers switch among their memberships per request; when the identity provider assigns the active tenant, select `CLAIM` with a distinct `claim-type` instead (see Choose a selector). Register this bean in a Spring configuration class. Names are illustrative; here the identity provider issues one `tenant_id` claim per membership.

```kotlin
import io.cratis.arc.springboot.TenantAccessEvaluator
import org.springframework.context.annotation.Bean

@Bean
fun tenantAccess() = TenantAccessEvaluator { tenant, context ->
    val caller = context.principal
    tenant.value().isNotBlank() && !tenant.isDefault && caller?.isAuthenticated == true &&
        caller.claims.any { it.type == "tenant_id" && it.value == tenant.value() }
}
```

`constrain-to-authenticated-claims` defaults to true. The built-in evaluator checks the configured `claim-type` only for authenticated callers with nonempty memberships; fixed/development selections bypass the check. Setting it false allows all selections in the built-in evaluator. Neither mode substitutes for positive admission. For grants outside claims, implement the same `TenantAccessEvaluator.isAllowed` contract against your authoritative policy.

## Choose a selector

Properties below are relative to `cratis.arc.tenancy`. Keep one resolver unless multiple contracts must coexist.

| `resolvers` setting | Input and behavior |
|---|---|
| `HEADER` (default) | Case-insensitive `header-name`, normally `x-cratis-tenant-id`; e.g. `header-name=X-Workspace`. If unset it inherits `cratis.arc.tenant-header`. |
| `QUERY` | Exact `query-parameter-name`, normally `tenantId`; e.g. `query-parameter-name=workspace` selects from `?workspace=north`. Servlet capture takes the first value. |
| `CLAIM` | Exact `claim-type`, normally `tenant_id`; e.g. `claim-type=active_workspace`. First nonblank match, explicit context claims before principal claims. If active selection and grants use different claims, distinguish them in the evaluator. |
| `SUBDOMAIN` | Set `base-domain=dispatch.example`. A single valid label immediately before the normalized domain selects the tenant; otherwise it tries `header-name`. Trust the host and secure the fallback equally. |
| `FIXED` | Set `fixed-tenant-id=north` for one deployment-wide tenant. Without an override it selects `development`. |
| `DEVELOPMENT` | Same behavior and option as fixed; use `resolvers=DEVELOPMENT` only on the local host. |

For ordered selection, `resolvers=CLAIM,HEADER` tries the header only if the claim has no answer, not after a membership denial. Startup configuration rejects an empty list, null or repeated strategies, blank required inputs and invalid subdomain bases (use two or more valid DNS labels, not an IP address).

For a custom source register a `TenantIdResolver` bean. Return null for no answer. For example, map verified issuer codes to internal IDs:

```kotlin
@Bean
fun workspaceResolver() = TenantIdResolver { context ->
    if (context.principal?.isAuthenticated == true && context.claim("dispatch_region") == "N")
        TenantId("north") else null
}
```

The core types live in `io.cratis.arc.tenancy`. Outside Spring, pass `TenantResolutionContext(headers = ..., query = ..., host = ..., claims = ..., principal = ...)` with only the inputs you have. Call `resolver.resolve(context)`. Construct `HeaderTenantIdResolver`, `QueryStringTenantIdResolver` (also `QueryTenantIdResolver`), `ClaimTenantIdResolver`, `SubdomainTenantIdResolver`, `FixedTenantIdResolver` or `DevelopmentTenantIdResolver` with `TenancyOptions` (`headerName`, `queryParameterName`, `claimType`, `baseDomain`, `fixedTenantId`). For example `CompositeTenantIdResolver(listOf(workspaceResolver(), HeaderTenantIdResolver()))` takes the first nonblank ID. Apply admission yourself outside the Spring request path.

## Scope work and select storage

`TenantId.of("north")` and `TenantId("north")` wrap a string; `value()` returns it unchanged. `isDefault` matches `NOT_SET` and `DEFAULT`, not `DEVELOPMENT`. Read the captured `CommandContext.tenantId` or `QueryContext.tenantId` in request work rather than reparsing the header. In a suspend function, `currentTenant()` reads `TenantCoroutineContext` or returns null; `currentTenantOrNotSet()` returns `NOT_SET` instead. Do not assume a detached job inherits the request. After authorizing the job's tenant, bind it around both service resolution and execution:

```kotlin
suspend fun runJob(authorizedTenant: TenantId, work: suspend () -> Unit) {
    require(!authorizedTenant.isDefault && authorizedTenant.value().isNotBlank())
    withTenant(authorizedTenant) { work() }
}
```

Child coroutines inherit this context across dispatcher switches; exit restores the prior context. For synchronous JVM code use `TenantContextBridge.withTenant` with a `Runnable` or `Callable` and read `TenantContextBridge.currentTenant()` inside that blocking scope, not in place of the suspend accessor.

- **Chronicle:** supply a `TenantEventStoreProvider` for named namespaces. The standard resolver uses the default store for null; for a named namespace it asks the provider, then accepts the default store only on namespace match. For tenant-only work register `TenantEventStoreResolver { ns -> ns?.let(provider::provide) }`; have the provider return only the matching store or null. Use that same namespace for query reads.
- **Spring Data Mongo:** use `TenantAwareMongoOperationsResolver { id -> TenantMongoOperations(id, operationsByTenant.getValue(id)) }` with a trusted map of isolated operations. Arc checks the binding's ID, not the database behind it. Inside a tenant coroutine scope use `TenantContextMongoAccess.operations()` on the injected access instance. See `cratis-arc-connect-storage` for wiring.

Exercise both command and query routes: missing tenant, default sentinel, anonymous caller, missing grants and wrong grant must not touch business storage. Write the same ticket ID in two authorized tenants and verify each reads only its own destination.

## Publish a development directory

Register `@Bean fun dispatchTenants() = TenantsProvider { listOf(Tenant(TenantId("north"), TenantName("North depot"))) }` in development. `GET /.cratis/tenants` is discovery, not authorization; exclude real rosters from production or protect the route. Multiple ordered coroutine providers precede ordered `AsyncTenantsProvider` beans (Java `CompletionStage`); the first entry for an ID wins. To compose explicitly use `TenantsProviderAggregator(listOf(dispatchTenants(), asyncProvider.asTenantsProvider())).provide()` in a coroutine. `AsyncTenantsProviderAdapter` performs the same adaptation; `provideAsync(scope)` and `provideBlocking()` bridge the aggregator for JVM callers.

## Not supported in this SDK

- No ingress-verification declaration: enforce verification at ingress and keep a positive host admission policy.
- No duplicate-header preservation requirement: Spring captures one value per header name; reject ambiguous selectors at ingress before capture.
- No strict validator-membership switch: deny in `TenantAccessEvaluator` before command or query execution, not in suppressible validation.
