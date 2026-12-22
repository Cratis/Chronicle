<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/kotlin.md -->
# Host an Arc application with Kotlin and Spring Boot

## Contents

- Start the host
- Configuration
- Authentication
- Identity details and development rosters
- Introspection and built-in routes
- Serve a frontend
- Not supported in this SDK

## Start the host

Arc mounts on Spring Boot through its starter; the Gradle plugin generates the endpoint adapters at build time. Names are illustrative. In `settings.gradle.kts`, configure `pluginManagement { repositories { mavenCentral(); gradlePluginPortal() } }` so Gradle can resolve the Arc plugin. It applies Kotlin/JVM and KSP.

```kotlin
plugins {
    id("io.cratis.arc") version "<version>"
    kotlin("plugin.spring") version "<kotlin-version>"
    id("org.springframework.boot") version "<spring-boot-version>"
    id("io.spring.dependency-management") version "<version>"
}

repositories { mavenCentral() }

dependencies {
    implementation("io.cratis:arc-spring-boot-starter:<version>")
    implementation("org.springframework.boot:spring-boot-starter-webmvc")
}
```

```kotlin
@SpringBootApplication
class DispatchApplication

fun main(args: Array<String>) {
    runApplication<DispatchApplication>(*args)
}
```

Add a finite read model in the plugin-processed module:

```kotlin
import io.cratis.arc.artifacts.ReadModel
import io.cratis.arc.authorization.AllowAnonymous
import io.cratis.arc.queries.Path

@ReadModel
@AllowAnonymous
data class Depot(val code: String) {
    companion object {
        @JvmStatic
        @Path("/api/depots")
        fun all(): List<Depot> = listOf(Depot("north"))
    }
}
```

Run `./gradlew bootRun`; `curl http://localhost:8080/api/depots` should return a successful query result whose `data` contains `{"code":"north"}`. Anonymous access is intentional only for this public example. For a 404, check the generated module is on the runtime classpath: Spring collects service-loaded `ArcArtifactModule` implementations and module beans. For trusted in-process calls use the `CommandPipeline` or `QueryPipeline` bean instead of making a loopback HTTP request.

For event sourcing, use `io.cratis:cratis` instead of assembling the starters separately; set `cratis.chronicle.event-store` and see `cratis-chronicle-connect-application`. Use `io.cratis:arc-chronicle-spring-boot-starter` directly only for the narrower integration dependency. For persistence without Chronicle, add `io.cratis:arc-spring-data-jpa` or `io.cratis:arc-spring-data-mongodb`.

Routes are the prefix, the package segments and the operation name in kebab case; commands are `POST`. Keep all package segments by default and skip only a known package prefix, in both the host property and the plugin. A model mistake surfaces at build time as an `ARCKSP` compiler error. Verify by sending a query to the route of a registered read model and expecting its data.

## Configuration

All keys are Spring Boot properties under `cratis.arc`. For example, if the gateway requires a different prefix, set `cratis.arc.endpoints.route-prefix=operations` in `application.properties` **and** `cratisArc { endpoints { routePrefix.set("operations") } }` in Gradle. The host checks generated route options for consistency at startup. An explicit `@Path` is not a conventional route.

For a constrained service, for example:

```properties
cratis.arc.maximum-request-body-bytes=65536
cratis.arc.request-timeout=10s
cratis.arc.coroutine-parallelism=2
cratis.arc.coroutine-queue-capacity=32
cratis.arc.observable-queries.maximum-connections=50
```

| Key | Default | Effect |
| --- | --- | --- |
| `endpoints.route-prefix` | `api` | Prefix for conventional routes. |
| `endpoints.segments-to-skip-for-route` | `0` | Leading package segments omitted from routes. |
| `endpoints.include-command-name-in-route`, `endpoints.include-query-name-in-route` | `true` | Append the operation name to its route. |
| `endpoints.enable-query-http-method` | `true` | Accept HTTP `QUERY` alongside GET. |
| `correlation-header` | `X-Correlation-ID` | Correlation request and response header. |
| `correlation-enabled` | `true` | Set `false` when the application owns correlation itself. |
| `expose-exception-details` | profile-derived | Unset: on only for the `dev`, `development` or `local` profile. |
| `request-timeout` | `30s` | Async request and first-result ceiling. |
| `coroutine-parallelism` | `4` | Concurrently executing Arc requests. |
| `coroutine-queue-capacity` | `256` | Admitted requests waiting to execute. |
| `overload-retry-after-seconds` | `5` | `Retry-After` when admission is exhausted. |
| `maximum-request-body-bytes` | `1048576` | Largest command or `QUERY` body. |
| `command-scope-completion-timeout` | `5s` | Timeout for each command execution-scope completion. |
| `command.maximum-caller-allowed-severity` | `Warning` | Highest validation severity a caller may let through. |
| `command.ignore-caller-allowed-severity` | `false` | Ignore the caller's severity header. |
| `platform-identity.enabled` | `false` | Forwarded platform identity headers; see below. |
| `identity-cookie-secure-policy` | `auto` | `always`, `never` or `auto` (secure on HTTPS and every non-development profile). |
| `tenant-header`, `tenancy.*` | `x-cratis-tenant-id`, header resolver | `tenancy.resolvers` selects ordered strategies; `required` rejects missing tenants; `header-name`, `query-parameter-name` (`tenantId`), `claim-type` (`tenant_id`), `base-domain` and `fixed-tenant-id` configure strategy inputs. Keep `constrain-to-authenticated-claims` enabled. See `cratis-arc-isolate-tenant`. |
| `spring-data.jpa.command-transactions-enabled`, `spring-data.mongodb.command-transactions-enabled` | `false` | See `cratis-arc-connect-storage`. |

Observable queries, under `observable-queries`: `wait-for-first-result-timeout` (`30s`), `keep-alive-interval` (`30s`, zero disables), `connection-timeout` (`30m`), `maximum-connections` (`1000`), `maximum-subscriptions-per-connection` (`100`), `outbound-buffer-capacity` (`64`), `maximum-inbound-message-size` (`65536`), `overload-retry-after-seconds` (`5`), `web-socket-enabled` (`true`), `allowed-origins` (empty: same origin only).

WebSocket upgrades need `org.springframework:spring-websocket` on the application classpath; absent or disabled, SSE remains available. Allow only explicit trusted browser origins when the frontend is cross-origin.

The Gradle `cratisArc` extension describes the same routes to the proxy generator and must match the host: `endpoints.routePrefix`, `endpoints.segmentsToSkip`, `endpoints.includeCommandNames`, `endpoints.includeQueryNames`, `endpoints.enableQueryHttpMethod`. Other extension options: `moduleName` (defaults to the project name), `dependencyVersion`, `manageDependencies` (`true`: adds the runtime and processor dependencies), and `proxies.enabled`, `proxies.outputDirectory` (unset skips generation), `proxies.removeStaleGeneratedFiles`, `proxies.segmentsToSkip`, `proxies.useProxyFileSuffix`, `proxies.mapType(...)`, `proxies.mapPackage(...)`.

## Authentication

`AuthenticationHandler` beans form one chain in Spring `@Order`. Returning `AuthenticationResult.ANONYMOUS` lets the next handler run; success or failure is terminal. A rejected credential answers 401; a principal without permission answers 403.

```kotlin
@Bean
@Order(10)
fun bearerAuthentication(tokens: TokenVerifier): AuthenticationHandler = AuthenticationHandler { context ->
    val header = context.header("Authorization") ?: return@AuthenticationHandler AuthenticationResult.ANONYMOUS
    val verified = tokens.verify(header)
        ?: return@AuthenticationHandler AuthenticationResult.failed(AuthenticationFailureReason.of("invalid-token"))
    AuthenticationResult.succeeded(
        ArcPrincipal(
            name = verified.name,
            isAuthenticated = true,
            roles = verified.roles,
            id = verified.subject,
            authenticationScheme = "Bearer"
        )
    )
}
```

`TokenVerifier` is application-owned and must verify signature, issuer, audience and lifetime.

- With Spring Security on the classpath, Arc maps the request's `Authentication` into an `ArcPrincipal` (authorities prefixed `ROLE_` become roles). Without it, Arc uses the servlet principal. Prefer the framework's authentication when the application already has it.
- The unsigned `x-ms-client-principal` family of forwarded headers is ignored unless `cratis.arc.platform-identity.enabled=true` and an `ArcPlatformIdentityTrust` bean verifies the ingress boundary on each request. The default trust policy rejects everything; require an authenticated, isolated ingress that strips and replaces client-supplied identity headers.

Register a named policy as a bean; the bean name is the policy key:

```kotlin
@Bean
fun dispatchOnly() = AuthorizationPolicy { principal ->
    if ("dispatcher" in principal.roles) AuthorizationResult.success()
    else AuthorizationResult.failure("dispatcher required")
}
```

Register shared `CommandFilter` / `QueryFilter` beans for pipeline checks; use `cratis-arc-authorize-request` for per-operation requirements. For resources participating in a command, register a `CommandExecutionScope` bean: `begin(context)` acquires the scope, `complete(context, result)` inspects the outcome and may return a replacement result. The command pipeline uses Spring order for scope registration.

## Identity details and development rosters

One `IdentityDetailsProvider<T>` bean enables `GET /.cratis/me`:

```kotlin
data class StaffDetails(val displayName: String)

@Bean
fun identityDetails(staff: StaffDirectory): IdentityDetailsProvider<StaffDetails> =
    object : IdentityDetailsProvider<StaffDetails> {
        override val detailsType = StaffDetails::class.java

        override suspend fun provide(context: IdentityProviderContext): IdentityDetails<StaffDetails> =
            IdentityDetails(
                isUserAuthorized = staff.canEnter(context.id),
                details = StaffDetails(context.name)
            )
    }
```

`StaffDirectory` is an application bean that checks entry by verified identity ID. On success the response sets the JavaScript-readable `.cratis-identity` cookie (path `/`, SameSite=Lax); it carries presentation data, not a credential. Do not include secrets. `isUserAuthorized = false` returns 403 from `/.cratis/me`; it protects no command or query.

`TenantsProvider` and `UsersProvider` beans feed `/.cratis/tenants` and `/.cratis/users` for development tooling; without them both return an empty array.

```kotlin
@Bean
@Profile("dev", "development", "local")
fun developmentTenants() = TenantsProvider {
    listOf(Tenant(TenantId.of("north"), TenantName("North depot")))
}

@Bean
@Profile("dev", "development", "local")
fun developmentUsers() = UsersProvider {
    listOf(
        User(
            ArcPrincipal(name = "dana@example.test", isAuthenticated = true, roles = setOf("dispatcher"), authenticationScheme = "aad"),
            mapOf("depot" to "North")
        )
    )
}
```

Scope these beans to a development profile: the rosters authenticate nobody, and Arc serves them anonymously.

## Introspection and built-in routes

Arc's own layer serves `GET /.cratis/commands`, `/.cratis/queries`, `/.cratis/users`, `/.cratis/tenants` and `/.cratis/identity-details/schema` anonymously by default; restrict them with a Spring Security chain or at the ingress on deployed hosts. `cratis.arc.introspection.enabled=false` unmaps `/.cratis/commands`, `/.cratis/queries` and `/.cratis/authorization`. `cratis.arc.introspection.roles=a,b` requires an authenticated caller with one of those roles, even in Development. When it is unset, the catalogs stay anonymous, the manifest requires sign-in outside Development, and Arc logs a startup warning outside Development. `/.cratis/users`, `/.cratis/tenants` and the identity-details schema are not affected. `/.cratis/me` requires an authenticated principal. `/.cratis/queries/health` requires authentication whenever authentication handlers are registered.

To list the registered endpoints in code, inject `IntrospectionService` (`io.cratis.arc.introspection`): `commands` and `queries` return the same descriptors the two listing routes serve.

Inject `QueryHealthTracker` for `snapshot()` or collect `observe()` for health changes. With `io.cratis:arc-observability-spring-boot-starter` and a Micrometer `ObservationRegistry`, the `cratis.arc.observability` flags `enabled`, `correlation-baggage-enabled` and `correlation-logging-enabled` default on; disable individual propagation or logging integrations when the host owns them.

The observability starter records these Micrometer observations, each tagged `arc.operation` and `arc.outcome`, plus `arc.artifact` (the command class) or `arc.query` (the query name):

| Observation | Covers |
| --- | --- |
| `arc.command` | Command execution and validation |
| `arc.query` | One-shot queries |
| `arc.observable.query` | Live query subscriptions |
| `arc.authentication` | Authentication handlers |
| `arc.identity.details` | Identity detail providers |

The correlation filter gives every servlet request one correlation id, Arc endpoints and ordinary `@RestController` routes alike.

- On the servlet thread, for example in a servlet filter or blocking controller, read it with `ArcCorrelation.of(request)` (`io.cratis.arc.springboot`); it is null when correlation is disabled.
- MDC holds it under `arc.correlation_id` only on the servlet thread while the filter chain runs.
- A suspending Arc handler resumes on another thread: read `correlationId` from the `CommandContext` or `QueryContext`. The observability starter re-binds MDC on each coroutine resume only while `cratis.arc.observability.correlation-logging-enabled` is on; do not rely on servlet MDC inside a suspending handler.

Add `io.cratis:arc-openapi-spring-boot-starter` for generated OpenAPI 3.1 at `/v3/api-docs` and `/.cratis/openapi.json`. Protect these routes too if metadata is private.

The document is built once at startup from the generated modules and follows `cratis.arc.endpoints`:

- It lists every command (`POST`), its `/validate` sibling, every query (`GET`), the identity-details schema and, with an identity provider, `/.cratis/me`. The optional `QUERY` method and conventional controllers are not included.
- Enums are numeric with names in `x-enumNames`; concepts appear as their underlying scalar; secured operations reference a `Bearer` scheme and carry `x-roles`, `x-policy` and `x-authenticationSchemes`.
- It describes Arc's default wire format. To replace it, declare your own `ArcOpenApiDocument` bean: Arc skips generation and serves yours on both routes. With your own `io.swagger.v3.oas.models.OpenAPI` bean alone, Arc neither generates nor serves a document, so serve yours yourself. A handler you map on one of the routes wins for that route only; the document is still generated and served on the other. Inject either type to read the generated document.

## Serve a frontend

Package the built frontend under `src/main/resources/static/` (including `index.html` for `/`). For SPA deep links, forward only known browser navigation routes to `/index.html` with Spring MVC; do not forward unknown API or `/.cratis/` paths.

## Not supported in this SDK

- Standalone Arc listener, port groups or controller opt-out: mount the starter in Spring MVC; separate services/listeners at deployment when isolation matters.
- Dedicated session/workload/personal-token verifiers or caller-kind capability groups: verify credentials in the identity service or Spring Security and authorize operations against the verified principal. Signed AuthProxy forwarding and on-behalf verification are default-off `cratis.arc.forwarded-identity` and `cratis.arc.on-behalf-of`; unsigned platform headers are not delegation.
- Protected-read rollout controls: enforce admission policy explicitly in application services. Availability is on once an `AvailabilityOptions` bean exists (`cratis-screenplay-availability`); do not substitute UI visibility for a server check.
- Arc switches for explorer names, OpenAPI dialect or an embedded event model viewer: supply separate documentation/tooling if needed. Catalog access is configured through `cratis.arc.introspection.*`.
- Arc static file policy or automatic SPA fallback: use Spring resources or a frontend server. Configure transport-level header, idle, write and shutdown limits on the servlet container or ingress.
- Host-level JSON metadata-context or calendar-zone options: customize Spring’s Jackson mapper without replacing Arc’s customizer, and pass the application zone explicitly to calendar logic.
- Graph view projection or an Arc MCP host adapter: use the owning graph service or a separately secured protocol adapter to intentionally exposed operations.
