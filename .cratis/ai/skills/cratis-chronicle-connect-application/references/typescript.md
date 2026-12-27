<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/typescript.md -->
# Connect a Node server

## Contents

- Setup (below)
- Open the store and verify registration
- Transport and credentials
- Application options
- Behavior patterns
- Not supported in this SDK

Install `@cratis/chronicle`, its `@cratis/fundamentals` peer and `reflect-metadata`. Load `reflect-metadata` before decorated modules. Use standard decorators and an ES2022 target; only enable `experimentalDecorators` and `emitDecoratorMetadata` together for a legacy decorator build. Declare field types explicitly rather than relying on the transpiler to emit runtime metadata. Names below are illustrative.

## Open the store and verify registration

```ts
import 'reflect-metadata';
import { randomUUID } from 'node:crypto';
import assert from 'node:assert/strict';
import { field } from '@cratis/fundamentals';
import { ChronicleClient, ChronicleOptions, eventType } from '@cratis/chronicle';

@eventType()
class BerthReserved {
    @field(String) berth = 'A7';
}

// Inject a credential-bearing URI with skipTlsValidation=false; never log it.
const uri = process.env.CHRONICLE_URI;
if (!uri) throw new Error('Configure CHRONICLE_URI');
const client = new ChronicleClient(ChronicleOptions.fromConnectionString(uri));
try {
    const store = await client.getEventStore('harbor', 'wiring-test');
    const result = store.registrationResult;
    if (result?.state !== 'successful') throw new Error(`Registration: ${result?.state}`);

    // Disposable integration test only, not a production readiness probe.
    const id = randomUUID();
    assert.ok((await store.eventLog.append(id, new BerthReserved())).isSuccess);
    const read = (ns: typeof store) => ns.eventLog.getForEventSourceIdAndEventTypes(id, [BerthReserved]);
    assert.equal((await read(store)).length, 1);
    assert.equal((await read(await client.getEventStore('harbor', 'isolation-test'))).length, 0);
} finally {
    client.dispose();
}
```

In a server, keep the client until shutdown, not just until the request completes. A store lookup uses `RegistrationMode.Inline` by default: it ensures the store exists and registers artifacts. Select `RegistrationMode.EventTypesOnly` to register only event types, or `RegistrationMode.AtDeployment` when provisioning and artifact registration happen outside the client. Handles are cached by store, namespace and registration mode. On reconnect cached stores use their selected mode again. Handle lookup rejection as well as unsuccessful registration. Inspect `attemptId`, `reason`, `state` (`not-run`, `in-progress`, `successful`, `partially-failed`, `failed`), `projections`, `failures` and `error`; fix invalid definitions rather than repeatedly opening the store. `observerLiveness` is `unknown`: registration does not establish catch-up. Use `await client.getEventStores()` and `await store.getNamespaces()` for inventory (entries expose `.value`).

Pass the authorized namespace explicitly. Alternatively set `namespaceResolver: () => authorizedRequestContext().namespace` in the factory options, then omit the second lookup argument. The resolver may be async and must return a nonblank name. An explicit namespace wins; without either, the namespace is `Default`.

## Transport and credentials

- `ChronicleOptions.development()` supplies local client credentials at localhost:35000 with TLS verification skipped. Omitting credentials from another URI also selects development credentials, **not** anonymous access.
- Supply `chronicle://<encoded-client-id>:<encoded-secret>@kernel.example?skipTlsValidation=false` or use `?apiKey=<encoded-key>&skipTlsValidation=false`, not both. `auth=none` overrides credentials; use only with an intentionally unauthenticated endpoint. Reject startup on `RejectedChronicleCredentials`; correct the deployed secret.
- TLS is on but verification defaults off. Set `skipTlsValidation=false`; for a private CA add `caCertificatePath=/run/trust/ca.pem`. For mutual TLS add `certificatePath=/run/identity/client.p12` (PKCS#12 or PEM chain plus private key) and `certificatePassword` if protected. URL-encode query values. `disableTls=true` instead removes encryption; do not send production credentials over plaintext.
- Direct hosts default to port 35000; use a comma-separated authority such as `kernel-a:35000,kernel-b:35001` for several candidates. Alternatively `chronicle+srv://<credentials>@cluster.example?skipTlsValidation=false` resolves `_chronicle._tcp.cluster.example` each connect/reconnect. SRV takes one host; `srvNameServer=10.0.0.53:5353` overrides system DNS (default resolver port 53).
- `loadBalancer=round-robin` cycles candidates from a random starting point; `random` samples each attempt; the default `least-connections` probes current counts and randomizes ties.
- `connectTimeout: 15000` in factory options bounds each compatibility probe in milliseconds (default 10000, whole number 1–4294967295), not all startup retries or registration. A client that has never connected also retries a TLS setup that does not work (an untrusted or expired certificate, a wrong host name) only for that long, then rejects with `ChronicleTlsConnectionFailed`, whose message holds the Node.js error code. Fix the certificate or the trust store and call again; the client stays usable. A client that has connected before keeps retrying. An older client retries without this limit. Correct an `IncompatibleChronicleServer` mismatch; use URI `skipCompatibilityCheck=true` only after independent verification. A `chronicle+srv://` host without `_chronicle._tcp` SRV records rejects with `ChronicleSrvResolutionError`; fix the DNS zone or use a `chronicle://` host list.
- A management call the kernel refuses (definitions, jobs, observers, identities, namespaces) rejects with an `Error` named `ChronicleCallFailed`; its message joins the authorization reason, validation messages and server errors. Test `error.name`, the class is not exported. Appends report refusals through their result instead.
- A unary call, including a plain append, that runs past `defaultCallDeadline` (60 seconds; `Infinity` disables it) rejects with the exported `CallDeadlineExceeded`. Its outcome is unknown: the kernel may have applied the write, so reconcile a timed-out plain append before retrying. If you used `appendOnce` or `appendManyOnce` from the first attempt, retry with the original key and unchanged input and order.
- Read-model reads by key without a session, and reads of all instances or a page of them, are retried when the kernel answers `UNAVAILABLE`: up to four times, waiting at most 10 seconds in total and never past the call's deadline. An unreachable kernel therefore fails such a read later than before. Appends, session reads (including decision reads computed in a session), snapshot reads and observation streams are not retried. Do not add your own retry around a read, and decide yourself whether an append is safe to repeat.
- Keep session monitoring on for services. For an append-only job, factory option `skipKeepAlive: true` or URI `skipKeepAlive=true` suppresses it; either enables skipping. Hosting reactors or reducers this way fails with `ClientObserversRequireKeepAlive`.
- For larger payloads set `maxReceiveMessageSize: 160 * 1024 ** 2` or `maxSendMessageSize` independently in factory options (bytes; each defaults to 100 MiB). `null` defers to gRPC, not necessarily unlimited.

## Application options

Pass these as the second argument of `ChronicleOptions.fromConnectionString(uri, options)` or the argument of `development(options)`. Callback and service names below stand for application implementations.

- **Selection:** import decorated modules before constructing the client or use `discoveryPatterns: ['dist/domain/**/*.js']` for emitted modules. Plain JS has no default scan; a TS process scans `.ts`/`.tsx`, excluding declarations, specs, tests, dependencies and build output. `[]` turns scanning off. A matched file that fails to import rejects `getEventStore(...)` with `Could not import discovered file '<path>'` and the cause attached. With standard decorators, a read model whose mappings are only on properties is not registered by importing it: add a class-level mapping decorator or match its module with a discovery pattern. Inspect `getEventTypeJsonSchemaFor(BerthReserved)` from `@cratis/chronicle/events` in the built process if a field is missing. Supply `clientArtifactsProvider: deployedCatalog` to replace the default discovery-backed provider.
- **Activation:** `artifactActivator: (type, context) => container.activate(type, context)` supplies an activation with `instance` and optional `run`, `complete`, `dispose` hooks. `readModelReactorActivator` accepts the read-model-specific activation context for that pipeline. `complete` runs after the handler, also when it failed, then `dispose`. A rejecting `complete` fails that delivery with `ArtifactCompletionFailed` (`completionError`, `processingError`), so the partition fails.
- **Observation:** `multiplexObservation: false` opts out of shared observation streams; multiplexing is on by default.
- **Storage:** `defaultSinkTypeId: 'SQL'` selects the read-model sink (default `MongoDB`; `InMemory` for volatile data or `None` for no sink). `defaultGraphSinkTypeId: 'InMemoryGraph'` selects volatile graph storage instead of `Neo4j`. Neither changes the event log.
- **Naming:** `readModelNamingPolicy: identifier => identifier.toLowerCase()` changes read-model names, not event field serialization; the callback also receives the optional model type.
- **Concurrency:** `concurrencyScopeStrategy: ConcurrencyScopeStrategies.none` (enum from `@cratis/chronicle`) disables the default optimistic scope. Alternatively supply a sync/async callback returning a scope or `undefined` for no check. Explicit scopes bypass it; callback failure prevents the append.
- **Enrichment:** `eventEnrichmentProviders: [(content, ctx) => { content.partition = ctx.namespace; }]` sets a declared cross-cutting field on serialized content, not on `ctx.event`. Providers may be async; the default list is empty.
- **Reactor results:** `reactorResultHandler: (result, ctx, type, storeName, ns) => handleEffect(result, ctx, type, storeName, ns)` returns true only for a fully handled result; throw on failure. In an Arc application that passes its own client to `withChronicle`, this option must be `reactorCommandResultHandler(() => app.server, '<event store>')` from `@cratis/arc.chronicle`, or commands returned by reactors are silently not executed; Arc never changes a caller-owned client. See `cratis-arc-invoke-command`. `readModelReactorResultHandler` receives `(result, changeset, type, store, ns)` instead. Set `readModelReactorOnError: (error, changeset, type) => reportFailure(error, changeset, type)` for non-terminal activation, handler or effect failures; reporting does not retry.
- **Diagnostics:** `logger: { log: entry => applicationLog(entry) }` routes the client's own diagnostics to the application logger; each client has its own sink and `log` is called synchronously. An entry has `category`, `level` (`Verbose`, `Debug`, `Info`, `Warn`, `Error`), `message` and `attributes`. Entries are sanitized: a failure appears as its error type (attribute `error.type`) and, for gRPC, `rpc.grpc.status_code`; exception messages, stacks and event payloads are left out, so the text is only on the errors your own code catches. Do not log those verbatim: a caught error can contain the authorization server's raw response body, because a token request answered with an error status puts that body in its message and a call the kernel then rejects as unauthenticated can repeat it. Inspect them privately and log only the type, the status code and a redacted message. The sink should not throw; a failing sink does not change call results or acknowledgements. Without `logger` the entries go to OpenTelemetry `diag`, which discards them until the application calls `diag.setLogger(...)`; use one of the two paths, not both. Built-in telemetry uses convention span names; `telemetry.spanNames` accepts `legacy`/`convention` but neither changes naming. Source IDs are omitted by default; `telemetry: { eventSourceId: { mode: 'hmac', key: deploymentKey } }` uses SHA-256 with a nonempty `Uint8Array`. Select `raw` only if exposing identifiers is intended.

## Behavior patterns

`store.patterns` queries behavior the kernel has mined from recorded events; read [behavior patterns](typescript-patterns.md) only when asked for that.

## Not supported in this SDK

- `store.lookupNamespaceBinding(ns)` reads a namespace's status and incarnation without creating it, and `store.removeNamespace(ns, incarnation?)` removes one (with an incarnation, only if it is the current one; the default namespace cannot be removed). Both are optional on custom `IEventStore` implementations. Use authorized administrative tooling to create namespaces. `client.evictEventStores()` clears the handle cache and stops occurrence delivery on evicted handles without closing the shared transport.
- External OAuth server: set `ChronicleOptions.authentication` with `authority` (HTTPS; token endpoint discovered) or `tokenEndpoint`, an optional `scope`, and `tokenEndpointAuthMethod` (`client_secret_post` or `client_secret_basic`).
- No borrowed gRPC channel or automatic web middleware: configure transport on the owned client and authenticate/authorize in the host before resolving the namespace.
- Impose an outer startup budget in the host and gate traffic on the registration mode you selected. `ChronicleOptions.forShortLivedProcess(...)` disables keep-alive and omits discovered client-hosted observers; keep those observers in a long-lived service.
- No client options for drift/default-ID or generation validation, delivery generation, or observer concurrency. Assign stable identities and test schema/generation compatibility before deployment; size observer workloads separately.
- No process-wide unit-of-work lifecycle, serializer options, named sink defaults or factory overrides for identity/causation/correlation providers. Manage transaction and request context at the application boundary, declare fields explicitly, and select sink types rather than connection names.
- No public factory overrides for `programIdentifier`, `softwareVersion`, `softwareCommit` (read-only placeholder defaults) or connection lifecycle callbacks. Attach build metadata to host diagnostics and monitor client logs.
