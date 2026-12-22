<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/kotlin.md -->
# Connect a Kotlin application

## Contents

- Standalone client
- Transport
- Client customization
- Spring Boot
- Startup errors and tracing
- Not supported in this SDK

Use the `io.cratis:chronicle` dependency and a reachable kernel. In Spring Boot use `io.cratis:chronicle-spring-boot-starter` instead and let the container own the client. Names below are illustrative.

## Standalone client

Create one `io.cratis.chronicle.ChronicleClient` per process at startup. Inject the URI from a secret store; require `skipTlsValidation=false` and TLS in the deployment configuration. Never log the parsed URI either. In a suspend function:

```kotlin
val options = ChronicleOptions.fromConnectionString(System.getenv("CHRONICLE_URI"))
    .withArtifactsFrom("example.dispatch")
val client = ChronicleClient(options)
try {
    val store = client.getEventStore("Dispatch", "north")
    kotlinx.coroutines.withTimeout(30_000) { store.awaitRegistration() }
    // Serve requests against this partition until shutdown.
} finally {
    client.dispose()
}
```

With default connection options, the constructor dials the kernel and runs the compatibility preflight before it returns, so it can fail before returning the client and no operation is sent; there is no lazy connect. With `skipCompatibilityCheck=true`, do not rely on construction to detect an unreachable or incompatible kernel. With `skipKeepAlive=true`, a dial failure is recorded in the connection lifecycle instead of thrown by construction; it surfaces as `ChronicleConnectionFailed` on `awaitRegistration()` or the first append. Credentials are not checked at construction under any options: refused credentials surface on `awaitRegistration()` or the first append (see Startup errors and tracing). Store handles are cached by name and namespace; omitting the namespace selects the SDK default, not the current tenant. Automatic registration runs on connection and reconnect. **`awaitRegistration()` waits for the first pass to finish, even if that pass threw**; it can throw `ChronicleConnectionFailed` for a terminal connection failure. It is not an all-definitions-success result. The first append shares this gate. For explicit startup ownership use `options.withoutAutoRegistration()` before constructing the client and call `withTimeout(30_000) { store.registerAll() }` at startup: this ensures the store and surfaces thrown registration errors. Inspect diagnostics too: a rejected capture declaration is reported without aborting the pass. With auto-registration off, `awaitRegistration()` returns immediately.

For an integration test only, declare `@io.cratis.chronicle.events.EventType(id = "parcel-dispatched") data class ParcelDispatched(val dock: String)` in the scanned package. Use disposable namespaces:

```kotlin
val store = client.getEventStore("Dispatch", "test-north")
val id = java.util.UUID.randomUUID().toString()
check(store.eventLog.append(id, ParcelDispatched("B")).isSuccess)
check(store.eventLog.getForEventSourceIdAndEventTypes(id, listOf(ParcelDispatched::class)).size == 1)
check(!client.getEventStore("Dispatch", "test-south").eventLog.hasEventsFor(id))
```

Use `client.getEventStores()` to list names, `store.namespaces.getAll()` to inspect partitions and `store.namespaces.ensure("north")` only to create/ensure one intentionally. `client.evictEventStores()` clears the entire handle cache; obtain fresh handles afterwards. Neither eviction nor `client.close()` (equivalent to `dispose()`) deletes stored events.

## Transport

- `chronicle://host:35000` selects a direct endpoint; omit the port for 35000. Supply `client-id:client-secret@` before the host for deployment credentials (percent-encode components). `auth=none` explicitly suppresses authentication. Use `ChronicleOptions.development()` only for the matching local TLS kernel with development credentials.
- `chronicle://a,b?loadBalancer=round-robin&skipTlsValidation=false` distributes connections; alternatives are `random` and the default `least-connections`. `chronicle+srv://dispatch.example?skipTlsValidation=false` resolves a single DNS service name; add `srvNameServer` for a private resolver.
- TLS is on, but `skipTlsValidation` defaults to **true**. Set it to false for chain validation. Set `caCertificatePath` to a PEM/PKCS#7 bundle to **replace** platform trust; set `certificatePath` for mutual TLS (PKCS#12 or PEM chain plus PKCS#8 private key), and supply `certificatePassword` securely if required. `disableTls=true` uses plaintext, not merely relaxed validation.
- On connect an incompatible kernel throws `ChronicleServerIncompatible`: align client and kernel releases instead of retrying. `skipCompatibilityCheck=true` skips that preflight and capability discovery; use only with independently verified compatibility. `skipKeepAlive=true` dials without the session stream or watchdog, not merely with a longer heartbeat interval.
- `options.withMaxReceiveMessageSize(128 * 1024 * 1024)` changes the inbound byte limit (100 MiB by default; `null` restores gRPC's 4 MiB default). Extra URI keys are not transport configuration.

## Client customization

Set constructor properties before chaining the option helpers (a plain data-class `copy()` does not carry settings stored outside the constructor):

```kotlin
val options = ChronicleOptions(
    connectionString = ChronicleConnectionString.parse(uri),
    programIdentifier = "dispatch-worker",
    artifacts = applicationArtifacts,
    artifactActivator = applicationActivator,
    defaultSinkTypeId = documentSinkId,
    openTelemetry = telemetry
).withDefaultGraphSinkTypeId(graphSinkId)
 .withReadModelNamingPolicy { type -> type.simpleName }
 .withMultiplexObservation(false)
```

Here `ChronicleConnectionString` is in `io.cratis.chronicle.connection`. Use `artifacts: IClientArtifacts` only for an application-supplied inventory; otherwise narrow classpath discovery using `withArtifactsFrom(vararg packages)` (includes subpackages). Use `artifactActivator: IArtifactActivator` for dependency-aware construction. `programIdentifier` names the projection registrant; blank or `Unknown` (default) is not a meaningful registrant. Supply `openTelemetry` for application tracing or leave it unset for global OpenTelemetry.

The document sink defaults to `CHRONICLE_SINK_TYPE` or MongoDB, the graph sink to Neo4j. Naming policy maps a read-model class to its storage name (default: its read-model identifier), not event JSON field names. Keep names stable and unique. Multiplexing is on when negotiated with the kernel; disable only to use separate reactor/reducer streams.

`withAppendOutcomeObservers(observer)` sees every append result, accepted or rejected, before the append returns. A throwing observer is logged and skipped and does not change the result. In Spring Boot, declare `IAppendOutcomeObserver` beans.

## Spring Boot

```properties
cratis.chronicle.connection-string=${CHRONICLE_URI}
cratis.chronicle.event-store=Dispatch
cratis.chronicle.namespace=north
cratis.chronicle.artifact-packages=example.dispatch
```

Inject `IEventStore`; it delegates to the store for the namespace resolved at use. For background work pass the authorized namespace explicitly to `IChronicleClient.getEventStore`. Discovery otherwise starts from Boot's auto-configuration packages. Spring supplies an artifact activator; a `ReadModelNamingPolicy` bean customizes names. `cratis.chronicle.program-identifier` overrides the application name; `default-sink-type-id` selects document storage. `auto-discover-and-register=false` transfers registration ownership. `registration-timeout` bounds the starter's wait (30 seconds); it warns and proceeds on timeout, so enforce a stricter readiness policy separately.

`cratis.chronicle.namespace-resolution.strategy` defaults to `FIXED`. Choose `AUTHENTICATION` for a trusted principal (`namespace-resolution.claim`, default `tenant_id`), `HTTP_HEADER` for a **validated** header (`namespace-resolution.http-header`, default `x-cratis-tenant-id`), or `SUBDOMAIN` for a validated host. Override `IEventStoreNamespaceResolver` for application policy. Do not treat a caller-selected header as authorization. Every strategy except `FIXED` falls back to the `Default` namespace instead of failing: `AUTHENTICATION` when the request is unauthenticated or the token lacks the claim, `HTTP_HEADER` when the header is missing or blank, `SUBDOMAIN` for a host with two labels or fewer, and all three for work outside a request, such as a scheduled job or a reactor. So require authentication and reject a request without a valid tenant before it reaches Chronicle, and never use the injected `IEventStore` in background work; `cratis-platform-configure-environment` has the per-strategy fallback table. Servlet integration supplies request unit-of-work, causation and security identity filters; resolve identity after authentication. Disable individual features with `cratis.chronicle.unit-of-work.enabled=false`, `cratis.chronicle.causation.enabled=false` or `cratis.chronicle.identity.enabled=false`. Do not assume servlet filters run on a reactive host.

Outside the filters the SDK exposes `identityProvider.setCurrentIdentity(identity)`, `correlationIdManager.set(id)` and `causationManager.defineRoot(properties)`. Scope them to the work, then `clearCurrentIdentity()`, `clear()` and `clear()` respectively. Identity, causation and correlation are thread-local: they do not follow coroutine suspension or dispatcher changes, and a pooled thread keeps a value until it is cleared, so clear in `finally` on the thread that set it.

`store.identities.rename(subject, name)` changes the display name the kernel stores for an identity in this store and namespace; it does not change the `Identity` your process is currently using.

`store.patterns` queries behavior the kernel has mined from recorded events; read [behavior patterns](kotlin-patterns.md) only when asked for that.

## Startup errors and tracing

| Thrown by `registerAll()`; only written to standard error by the automatic pass | React |
| --- | --- |
| `ArtifactActivationFailed` | A discovered class has no usable constructor: give it a no-argument constructor or defaults, or configure an `IArtifactActivator` that resolves its dependencies |
| `ArtifactRegistrationFailed` | Some observers did not start; `failures` lists each `name` and `cause`. The others are running |
| `ProjectionRegistrationNotApplied` | The kernel accepted a projection but could not apply it; read `failure` and fix the definition |
| `ObserverHasNoHandlers`, `InvalidHandlerSignature` | A reactor or reducer has no handler, or a handler with parameters the client cannot supply; fix the method |

**Refused credentials.** With the defaults (automatic registration and the keep-alive session on), when the kernel refuses the connection, `awaitRegistration()` and an append that is still waiting for the first registration pass throw `io.cratis.chronicle.connection.ChronicleConnectionFailed` instead of waiting; the message names the gRPC status: `UNAUTHENTICATED` for a wrong client ID or secret, `PERMISSION_DENIED` for a client that is not permitted. Treat it as a configuration fault: report the process as not ready and correct the secret or the client's permissions. Do not add a retry loop: the client keeps reconnecting in the background and later calls succeed once the kernel accepts it. With `withoutAutoRegistration()` there is no such gate: `awaitRegistration()` returns immediately and a refused call fails with the gRPC `StatusException` of that call. A kernel that is unreachable when the client is constructed makes the constructor throw `io.grpc.StatusException: UNAVAILABLE`. If it stops answering before the first registration pass has started, nothing is thrown and `awaitRegistration()` and the first append wait, which is why the startup wait above is bounded with `withTimeout`. A pass that starts and then fails, for example because the kernel drops mid-registration, still lets the waiting callers through: the failure is written to standard error and registration is retried on the next connection, so `awaitRegistration()` returning does not prove that every artifact registered. After the first pass an append no longer waits for registration, but it still throws `ChronicleConnectionFailed` without calling the kernel while the connection stands refused; otherwise the call goes to the kernel, and an outage makes it fail with a gRPC `StatusException` or wait: handle all three. Connection problems are written to standard error as `[Chronicle] Connection lost: <status>`, not to a logging framework.

The client emits OpenTelemetry spans under the `io.cratis.chronicle` scope with no client setup when the application runs the OpenTelemetry SDK: `Chronicle append <EventType>`, `Chronicle appendMany`, `Chronicle observe <EventType>`, `Chronicle reduce <EventType>` and the `observe batch` / `reduce batch` variants. A refused append or throwing handler ends its span with an error. An observation span is **not** a child of the append span; correlate them by the `chronicle.event_source_id` attribute or the correlation ID.

## Not supported in this SDK

- API-key authentication, borrowed channels, a client dial-timeout option, tunable keepalive interval or outbound message limit — use a client-owned channel with deployment credentials, bound readiness separately and limit outgoing payloads in application code.
- A latest registration-result accessor, event-types-only/deployment registration modes, configurable registration retries or job/serverless presets — choose automatic registration or explicitly coordinate `registerAll()` and client lifetime. Namespace removal is not a client namespace operation; use authorized administrative tooling.
- Client-wide drift/generation validation and client-wide observer concurrency — pin generations per observer with `@GenerationDelivery`, bound reducers with `@Reducer(maxConcurrency = …)`, test stable identifiers and handler contracts, and size the workload separately.
- Client-wide serializer, append concurrency, unit-of-work lifecycle, append enrichment/origin and reactor outcome policies — define event contracts and operation-specific behavior in the workload; use request context or explicit units of work where applicable.
- Separate build/commit/activation identifiers or client-option session callbacks — attach deployment metadata to application telemetry and monitor readiness explicitly.
