<!-- cratis-ai-managed: skills/cratis-platform-configure-environment/references/kotlin.md -->
# Bind a Kotlin host to its Chronicle environment

## Contents

- Setup
- Configuration keys
- Namespace resolution
- Arc tenancy
- Fail-fast check
- Smoke check
- Diagnostics and credential safety
- Not supported in this SDK

Names such as `Fleet`, `contoso` and `fixture-probe` are illustrative.

## Setup

- **Spring Boot (default path):** add `io.cratis:chronicle-spring-boot-starter`. It binds the `cratis.chronicle` properties and creates the `ChronicleOptions`, the `IChronicleClient` (disposed with the context) and a singleton `IEventStore` that resolves the namespace on every access. It also registers a startup listener that waits for artifact registration. The starter also exposes the `ChronicleProperties` bean, so you can read the configured store name.
- **Plain Kotlin (no Spring):** add `io.cratis:chronicle`. Nothing is bound from configuration, and there is no fallback unless your code supplies one. Read your own environment variables, then pick the store and namespace explicitly:

```kotlin
import io.cratis.chronicle.ChronicleClient
import io.cratis.chronicle.ChronicleOptions
import io.cratis.chronicle.connection.ChronicleConnectionString

val connectionString = System.getenv("CHRONICLE_CONNECTION_STRING")
    ?: error("Missing Chronicle connection string")
val eventStoreName = System.getenv("CHRONICLE_EVENT_STORE")
    ?: error("Missing Chronicle event store")

val client = ChronicleClient(
    ChronicleOptions(
        connectionString = ChronicleConnectionString.parse(connectionString),
        programIdentifier = "fleet-service"
    )
)
val eventStore = client.getEventStore(eventStoreName)   // namespace Default
```

Every kernel call (`hasEventsFor`, `getEventStores`, `namespaces.getAll`, …) is a `suspend` function. Call it from a coroutine, or wrap it in `runBlocking` in blocking code such as a Spring MVC handler.

## Configuration keys

| Key | Selects | When unset |
| --- | --- | --- |
| `cratis.chronicle.connection-string` | The kernel | The development connection on `localhost:35000`, with no warning |
| `cratis.chronicle.event-store` | The event store | The literal name `Default` |
| `cratis.chronicle.namespace` | The namespace for the `fixed` strategy | `Default` |
| `cratis.chronicle.namespace-resolution.strategy` | `fixed`, `http-header`, `subdomain` or `authentication` | `fixed` |
| `cratis.chronicle.namespace-resolution.http-header` | The header that `http-header` reads | `x-cratis-tenant-id` |
| `cratis.chronicle.namespace-resolution.claim` | The claim that `authentication` reads | `tenant_id` |
| `cratis.chronicle.registration-timeout` | How long start-up waits for the kernel before it continues anyway | 30 seconds |

Keep the event store and the strategy in `application.yml`, and the connection string out of it:

```yaml
cratis:
  chronicle:
    event-store: Fleet
```

Supply the connection string from the deployment's secret provider as the environment variable `CRATIS_CHRONICLE_CONNECTION_STRING`. Spring's relaxed binding maps it onto `cratis.chronicle.connection-string`. Other keys follow the same pattern, for example `CRATIS_CHRONICLE_EVENT_STORE`.

Precedence, most explicit first:

1. A `ChronicleOptions` bean that you declare. It replaces the starter's options completely, so `cratis.chronicle.connection-string` is ignored unless your bean reads it. When a host reaches the wrong server, look for one of these first.
2. Spring property sources in Spring's usual order. Command-line arguments and JVM system properties beat environment variables, and environment variables beat `application*.yml`.
3. The starter's development default.

Values that matter per environment:

- `ChronicleConnectionString.DEVELOPMENT` and `ChronicleOptions.development()` are `localhost:35000` with the development client credentials. Use them for local work only.
- A connection string without user information still authenticates as the development client. For a local kernel that runs without authentication, add `?auth=none`, for example `chronicle://localhost:35000?auth=none`.
- TLS certificate validation is **off** by default for every connection string. That is the development allowance, and there is no separate switch for it. Any environment except local needs `?skipTlsValidation=false`. Unknown options are kept and silently ignored, so a misspelt option leaves validation off. TLS and credentials belong to `cratis-chronicle-connect-application`.
- An invalid connection string fails start-up when the starter parses it.

## Namespace resolution

The injected `IEventStore` asks the resolver for the namespace every time you read a member from it (`name`, `namespace`, `eventLog`, …). The client caches one store per name and namespace, so repeated resolution is cheap.

| Strategy | Configure | Signal missing |
| --- | --- | --- |
| Fixed (default) | `namespace: <name>` | Always the configured name |
| HTTP header | `namespace-resolution.strategy: http-header`; rename with `http-header:` | `Default` (also for a blank value) |
| Subdomain | `namespace-resolution.strategy: subdomain` | `Default` when the host has two labels or fewer |
| Authenticated claim | `namespace-resolution.strategy: authentication`; rename with `claim:` | `Default` for anonymous users or a missing claim |
| Custom | Declare an `IEventStoreNamespaceResolver` bean | Whatever you return |
| Explicit per call | `client.getEventStore(name, namespace)` | Not applicable |

Gotchas:

- **The header value is used verbatim.** The value is neither trimmed nor split, so `a,b` becomes the namespace `a,b`. Any caller can set the header, so use this strategy only behind a proxy that sets the header and strips it from callers.
- **Subdomain resolution takes the first label of the request's server name.** `www.example.com` becomes `www`, and an IP address such as `10.0.0.5` becomes `10`. Validate the host at ingress, and trust forwarded host information only from trusted proxies. On tenant-only paths, reject missing or unauthorized tenants before using the store.
- **The claim strategy reads the principal's claim map.** That works for a JWT, an OIDC user or an OAuth2 user. A plain `UserDetails` principal has no claims, so it always resolves to `Default`.
- **Resolution reads thread-bound state.** The servlet request and the Spring Security context are bound to the current thread. Read `eventStore.eventLog` (or the other members) on the request thread before you switch coroutine dispatchers or hand work to another thread. Otherwise the work resolves to `Default`. The header and subdomain strategies need a servlet (Spring MVC) request.
- **Outside a request** (scheduled jobs, start-up tasks, reactors started by an operator), every per-request strategy resolves to `Default`. Obtain the store explicitly instead.

A custom resolver replaces the strategy property. Here is one that reads a proxy-set header and rejects an ambiguous one:

```kotlin
import io.cratis.chronicle.EventStoreNamespaceName
import io.cratis.chronicle.namespaces.IEventStoreNamespaceResolver
import org.springframework.web.context.request.RequestContextHolder
import org.springframework.web.context.request.ServletRequestAttributes

@Bean
fun fleetNamespaceResolver(): IEventStoreNamespaceResolver = IEventStoreNamespaceResolver {
    val request = (RequestContextHolder.getRequestAttributes() as? ServletRequestAttributes)?.request
    val tenants = request?.getHeader("x-fleet-tenant").orEmpty()
        .split(',').map(String::trim).filter(String::isNotEmpty).distinct()
    when (tenants.size) {
        0 -> EventStoreNamespaceName.default.value
        1 -> tenants.single()
        else -> throw IllegalArgumentException("Ambiguous tenant header")
    }
}
```

Return a non-blank name. Compare against `EventStoreNamespaceName.default.value` (`"Default"`) to detect work that fell through.

For background work, name the namespace explicitly:

```kotlin
@Component
class NightlyFleetAudit(private val client: IChronicleClient, private val properties: ChronicleProperties) {
    fun storeFor(tenant: String): IEventStore = client.getEventStore(properties.eventStore, tenant)
}
```

## Arc tenancy

When Arc hosts the application, add `io.cratis:arc-chronicle-spring-boot-starter`. Arc passes the tenant ID it resolved to commands and queries as the tenant namespace.

- No tenant resolved: the injected `IEventStore` is used, which means Chronicle's own resolver applies.
- A tenant resolved: Arc uses the store from your `TenantEventStoreProvider` bean. Without one, it uses the injected store only when that store's namespace equals the tenant. Otherwise the command is rejected as invalid, and nothing is written to another namespace.

```kotlin
import io.cratis.arc.chronicle.TenantEventStoreProvider

@Bean
fun tenantEventStoreProvider(client: IChronicleClient, properties: ChronicleProperties) =
    TenantEventStoreProvider { tenant -> client.getEventStore(properties.eventStore, tenant) }
```

How Arc identifies the tenant is covered in `cratis-arc-isolate-tenant`.

## Fail-fast check

The development default is silent, so an environment that must not use it needs its own check. Run the check when the Spring environment is prepared. At that point the configuration is loaded but no bean exists, so it fails before the client connects. The messages are fixed and never include the value or the parser's error.

```kotlin
import io.cratis.chronicle.connection.ChronicleConnectionString
import org.springframework.boot.context.event.ApplicationEnvironmentPreparedEvent
import org.springframework.boot.runApplication
import org.springframework.context.ApplicationListener
import org.springframework.core.env.Profiles

fun requireChronicleBinding(value: String?, store: String?, allowedHost: String, allowedPort: Int) {
    if (value.isNullOrBlank()) error("Missing Chronicle connection string")
    if (store.isNullOrBlank()) error("Missing Chronicle event store name")
    val connection = runCatching { ChronicleConnectionString.parse(value) }.getOrNull()
        ?: error("Invalid or unsupported Chronicle connection string")
    if (connection.isSrv || connection.addresses.size != 1) {
        error("Chronicle connection string must name exactly one server")
    }
    val address = connection.addresses.single()
    if (!address.host.equals(allowedHost, ignoreCase = true) || address.port != allowedPort) {
        error("Chronicle connection string names a server that is not allowed here")
    }
}

fun main(args: Array<String>) {
    runApplication<FleetApplication>(*args) {
        addListeners(ApplicationListener<ApplicationEnvironmentPreparedEvent> { event ->
            val environment = event.environment
            if (environment.acceptsProfiles(Profiles.of("local"))) return@ApplicationListener
            requireChronicleBinding(
                environment.getProperty("cratis.chronicle.connection-string"),
                environment.getProperty("cratis.chronicle.event-store"),
                environment.getRequiredProperty("fleet.chronicle.allowed-host"),
                environment.getRequiredProperty("fleet.chronicle.allowed-port").toInt()
            )
        })
    }
}
```

- `getProperty` returns `null` when nothing supplied the key. The starter's development connection and `Default` store fallbacks are not visible there. If you provide a custom options bean, validate the values that actually reach the client.
- When several servers or SRV are allowed, keep both presence checks and rely on the smoke check.
- The deployment may also require certificate validation. In that case, reject `connection.skipTlsValidation` in this check too.
- Without Spring, run the same function on your connection and store inputs before you construct `ChronicleClient`.

## Smoke check

Read the store name and namespace the application actually resolved, and require the fixture's known event. Declare the fixture event with the event type ID that it was seeded with. Expose the endpoint to operators only. It returns names, never the connection string.

```kotlin
import io.cratis.chronicle.IEventStore
import io.cratis.chronicle.events.EventType
import kotlinx.coroutines.runBlocking

@EventType
data class EnvironmentProbeRecorded(val environment: String)

data class EnvironmentProbe(val eventStore: String, val namespace: String, val fixtureFound: Boolean)

@RestController
class EnvironmentProbeController(private val eventStore: IEventStore) {
    @GetMapping("/internal/environment-probe")
    fun probe(): EnvironmentProbe {
        val eventLog = eventStore.eventLog                   // resolve on the request thread
        val fixtureFound = runBlocking {
            eventLog.getForEventSourceIdAndEventTypes("fixture-probe", listOf(EnvironmentProbeRecorded::class))
                .isNotEmpty()
        }
        return EnvironmentProbe(eventStore.name, eventStore.namespace, fixtureFound)
    }
}
```

- Compare `eventStore` and `namespace` with the expected values, and require `fixtureFound`.
- With a per-request strategy, call the endpoint once per tenant that matters, with that tenant's real header, host or token. A call without the signal proves only `Default`.
- `eventLog.hasEventsFor("fixture-probe")` is a cheaper presence check. It proves that something exists, not that the fixture's event does.
- To spot a misspelt store or tenant, list what exists with `client.getEventStores()` (every store on the kernel) and `eventStore.namespaces.getAll()` (every namespace in the store). Both are `suspend` functions.

## Diagnostics and credential safety

- **Start-up:** with auto-registration on (the default), the starter waits up to `registration-timeout` for registration. It then logs `Chronicle artifacts registered with event store '<name>'`, which names the store but not the namespace. If a transient outage outlasts the timeout, startup continues with a warning and the client keeps retrying. A terminal `ChronicleConnectionFailed` during the wait (such as rejected credentials or an incompatible kernel) propagates and fails startup; the timeout is not a bean-creation failure. None of this proves the namespace or the data.
- **Rendering:** `ChronicleConnectionString.toString()` includes the user name and password, and so does `ChronicleOptions.toString()`. Never log either. To report a target, log `connection.addresses` (each renders as `host:port`) and `connection.isSrv`.

## Not supported in this SDK

- **Named connection fallback:** there is no orchestrator-injected named connection. Map the orchestrator's value onto `CRATIS_CHRONICLE_CONNECTION_STRING` in the deployment.
- **Derived event store name:** nothing is derived from the program. An unset store is the literal `Default`, so set `cratis.chronicle.event-store` in every environment.
- **Development-fallback warning:** the fallback is silent. Use the fail-fast check.
- **Header trust warning:** there is none. Review the strategy setting, and prefer `authentication`.
- **Ambiguous header rejection:** the header strategy does not reject several comma-separated values. Use a custom resolver like the one under Namespace resolution.
- **Health check:** there is no health indicator. Use the smoke check. Start-up registration is the only built-in readiness signal.
- **Credential-safe rendering:** there is no redaction helper. Render only the addresses and `isSrv`.
- **Event store start-up log without the starter:** the plain client logs nothing about the store. Log `eventStore.name` and `eventStore.namespace` yourself.
