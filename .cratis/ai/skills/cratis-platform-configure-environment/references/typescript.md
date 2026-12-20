<!-- cratis-ai-managed: skills/cratis-platform-configure-environment/references/typescript.md -->
# Bind a TypeScript host to its Chronicle environment

## Contents

- Prerequisites
- Configuration keys
- Register the client
- Event store name
- Namespace resolution
- Refuse to start on a missing binding
- Prove the binding
- Diagnostics
- Log a connection string safely
- Not supported in this SDK

Names such as `warehouse`, `contoso`, `chronicle.prod.internal`, `fixture-probe`, `FixtureSeeded` and `operator` are illustrative.

## Prerequisites

- **Plain SDK host:** `@cratis/chronicle`. It binds no configuration. The host reads its own environment variables and passes the values to `ChronicleOptions` and `getEventStore`.
- **Arc host:** `@cratis/arc.core` and `@cratis/arc.chronicle`. Arc reads `Cratis:Chronicle` from configuration and creates or adopts the client. Import `@cratis/arc.chronicle` once to add `withChronicle(...)` to the builder. The package also exports the function `withChronicle(builder, options)`, which does the same.

## Configuration keys

Arc host. `ArcApplication.createBuilder()` loads these unless you pass `configuration: false`:

| Key | Environment variable | Selects |
| --- | --- | --- |
| `Cratis:Chronicle:connectionString` | `Cratis__Chronicle__ConnectionString` | The kernel |
| `Cratis:Chronicle:eventStore` | `Cratis__Chronicle__EventStore` | The event store |
| `Cratis:Arc:tenancy:*` | `Cratis__Arc__Tenancy__*` | Where the tenant, and so the namespace, comes from (see Namespace resolution) |

- **Precedence, highest first:** options passed to `withChronicle` in code, then `Cratis__…` environment variables, then `appsettings.{environment}.json`, then `appsettings.json`. A `connectionString` or `client` passed in code replaces the configured connection string.
- **Environment name:** `DOTNET_ENVIRONMENT`, else `ASPNETCORE_ENVIRONMENT`, else `NODE_ENV`. An inherited `DOTNET_ENVIRONMENT` selects a different variant file than `NODE_ENV` suggests.
- **Files** are read from the working directory, and a missing file is skipped without a message. Pass `configuration: { file }` to `createBuilder` when the host starts from another directory.
- Keys are case-insensitive. Environment variables use `__` as the separator. Only these two Chronicle keys are bound.
- An empty value stops start-up with `Invalid Cratis configuration: …`. That message names the key, never the value. An unknown key under `Cratis:Chronicle` is reported as `Unknown Cratis configuration key`.

Plain SDK host. Read the same two variable names so deployment manifests stay the same across SDKs, and pass the values in code:

```typescript
const connection = process.env.Cratis__Chronicle__ConnectionString;
const eventStore = process.env.Cratis__Chronicle__EventStore?.trim();
if (!eventStore) throw new Error('The Chronicle event store name is missing.');
```

## Register the client

Plain SDK host (`requireChronicleBinding` is in Refuse to start on a missing binding):

```typescript
import { ChronicleClient, ChronicleOptions } from '@cratis/chronicle';

const client = new ChronicleClient(ChronicleOptions.fromConnectionString(requireChronicleBinding(connection)));
```

Run the bounded startup check in Prove the binding before accepting traffic. Call `client.dispose()` at shutdown.

- **Options:** `ChronicleOptions` has no public constructor. Use `fromConnectionString(value, options?)`, which takes a string or a parsed `ChronicleConnectionString`. For local work, use `ChronicleOptions.development(options?)`.
- **Development values:** `ChronicleConnectionString.Development` is `localhost:35000` with the development client (`ChronicleConnectionString.DEVELOPMENT_CLIENT` and `DEVELOPMENT_CLIENT_SECRET`). `ChronicleConnectionString.Default` is `chronicle://localhost:35000`.
- **No credentials still means credentials.** A value without credentials, `Default` included, authenticates with the development client. Only `?auth=none` turns authentication off, for a local kernel that runs without it.
- **TLS:** the client skips server-certificate validation unless the value sets `skipTlsValidation=false`. That default is what accepts the development kernel's self-signed certificate. The client warns once when it skips validation for a host that is not loopback. TLS and authentication options belong to `cratis-chronicle-connect-application`.
- **The parser never rejects an unknown shape.** A value without a `chronicle://` or `chronicle+srv://` scheme silently becomes `localhost:35000` with development credentials. That includes `prod.example.com:35000`, `https://…`, a misspelt scheme and a value with leading whitespace. Trim the value and check the scheme yourself.
- **An unreachable kernel never fails a call.** `getEventStore` and `getEventStores` retry with backoff until the kernel answers or the client is disposed. Terminal failures end the wait, such as an incompatible kernel, or `RejectedChronicleCredentials` after three credential rejections in a row. Bound any start-up wait with your own timeout.

Arc host with one tenant and a pinned kernel (`requireChronicleBinding` is in Refuse to start on a missing binding):

```typescript
import { ArcApplication, TenantResolverType } from '@cratis/arc.core';
import '@cratis/arc.chronicle';

const builder = ArcApplication.createBuilder({
    tenancy: { resolverType: TenantResolverType.Fixed, fixedTenantId: 'contoso' }
});
const configured = builder.configuration.Cratis?.Chronicle;
const eventStore = configured?.eventStore?.trim();
if (!eventStore) throw new Error('The Chronicle event store name is missing.');
const connectionString = requireChronicleBinding(configured?.connectionString).toString();
builder.withChronicle({ eventStore, connectionString });
const app = await builder.build();
await app.run();
```

This pins requests to `contoso` regardless of tenant headers. Do not supply a conflicting `tenancy.sources` setting. This validates configuration before registration; check the fixture before declaring the host ready.

- `withChronicle` needs `eventStore` and exactly one of `connectionString` or `client`. Otherwise it throws `Chronicle requires eventStore and exactly one of connectionString or client`. An Arc host has no development fallback, so a missing binding stops start-up.
- **With `connectionString`**, Arc creates the client through `ChronicleOptions.fromConnectionString` and disposes it with the application. Registration checks only that the value is present. The scheme gotcha above applies, so validate the value before `withChronicle`.
- **With `client`**, you own an `IChronicleClient`. Arc never disposes it, and the host can call `client.getEventStore(name, namespace)` for work outside a request.

## Event store name

- **Always explicit.** The plain SDK takes the name on every `getEventStore` call. Arc requires `eventStore`. No name is derived. `programIdentifier` (default `Unknown`) is causation metadata only and never names a store.
- **`getEventStore` creates the store** on the kernel when it is missing, and registers the client's discovered artifacts in it. A misspelt name gives a new, empty store that looks healthy. Check the name against `client.getEventStores()` before the first `getEventStore` in a check.

## Namespace resolution

Plain SDK host:

| Strategy | How |
| --- | --- |
| Fixed `Default` | Pass no namespace and set no resolver. `EventStoreNamespaceName.default` is the constant. |
| Fixed other name | Pass the namespace to every `getEventStore`, or set `namespaceResolver: () => 'contoso'`. |
| Explicit per call | `client.getEventStore('warehouse', 'contoso')` bypasses the resolver. Use it for jobs, seeding and per-tenant checks. |
| Header, subdomain or claim | Not built in. Use a custom `namespaceResolver` that reads the tenant your middleware stored in `AsyncLocalStorage`. |
| Custom | `namespaceResolver` in the options you pass to `fromConnectionString`. |

```typescript
import { AsyncLocalStorage } from 'node:async_hooks';
import { ChronicleClient, ChronicleOptions } from '@cratis/chronicle';

const currentTenant = new AsyncLocalStorage<string>();

export const runForTenant = <T>(tenantId: string, work: () => Promise<T>) => currentTenant.run(tenantId, work);

export const client = new ChronicleClient(ChronicleOptions.fromConnectionString(requireChronicleBinding(connection), {
    namespaceResolver: () => {
        const tenant = currentTenant.getStore();
        if (!tenant) throw new Error('No tenant for this work.');
        return tenant;
    }
}));
```

- Call `runForTenant` from your authentication middleware with the authenticated user's tenant claim. Take the tenant from a header only when a trusted proxy owns that header.
- The resolver runs on every `getEventStore` call without a namespace, in the caller's async context and before the client's store cache. It returns a string or an `EventStoreNamespaceName`, or a promise of either.
- **A missing tenant is an error here, not `Default`.** A thrown error, a rejected promise or an empty or whitespace-only result rejects `getEventStore`. An empty result rejects with `TypeError: namespaceResolver must return a non-empty namespace name.`. Throw when the tenant is missing, as above, unless the shared `Default` namespace is really meant.
- Keep the tenant in `AsyncLocalStorage`, never in a module-level variable. Concurrent calls resolve different namespaces.

Arc host:

- **Arc picks the namespace.** It passes the request's tenant on every Chronicle read and append, as `getEventStore(eventStore, tenantId ?? 'Default')`. A client's `namespaceResolver` is never called under Arc.
- **Without tenancy configured, any caller picks the namespace.** Arc still reads `x-cratis-tenant-id` from every request and uses the raw value as the namespace. To keep a single-tenant host in `Default`, pass `tenancy: { resolve: () => undefined }` to `createBuilder`.
- **Configured tenancy.** Set `Cratis:Arc:tenancy` or pass `tenancy` to `createBuilder` (details in `cratis-arc-isolate-tenant`). The table shows missing-signal behavior when tenancy is not required:

| `resolverType` | Namespace from | Signal missing |
| --- | --- | --- |
| `header` (default) | The `httpHeader` header, `x-cratis-tenant-id` unless renamed | `Default` |
| `query` | The `queryParameter` query parameter, `tenantId` unless renamed | `Default` |
| `claim` | The `claimType` claim of an authenticated principal, `tenant_id` unless renamed | `Default` |
| `subdomain` | The request host without `.{baseDomain}`, when exactly one label remains. `baseDomain` is required. | Falls back to the header, then `Default` |
| `fixed` or `development` | `fixedTenantId`, `development` unless set | Never missing |

- **Several sources:** `sources: [...]` (code only, not with `resolverType`) tries the sources in order, and the first non-empty one wins. Use `sources: [TenantResolverType.Subdomain]` to drop the header fallback that `subdomain` adds.
- **Enforcing a tenant:** for tenant-only traffic, set `required: true` to reject a missing tenant with 400 and enforce membership. `membershipClaim` rejects, with 403, a tenant that the authenticated caller's claim does not list. `resolve: (request, principal) => …` bypasses the built-in sources and checks; a custom resolver must enforce required tenancy and authorization itself. Use subdomains only behind validated host routing; review the header fallback as well.
- **Tenant format:** Arc lowercases a resolved tenant. It rejects with 400 any value that is not a single DNS-style label (`a-z`, `0-9`, `-`, at most 63 characters), so a comma-separated header list fails the request. Namespaces under Arc tenancy are therefore lowercase, so seed and check fixtures under the lowercase name. `fixedTenantId` must already be such a label, so it cannot be `Default`. Leave the tenant unresolved to get `Default`.
- **Explicit namespace:** an Arc-owned client offers no explicit-namespace call. Background work that acts for a known tenant registers a caller-owned `client` and calls `client.getEventStore(eventStore, tenant)`.

## Refuse to start on a missing binding

```typescript
import { ChronicleConnectionString } from '@cratis/chronicle';

const allowed = { host: 'chronicle.prod.internal', port: 35000 };

export function requireChronicleBinding(raw: string | undefined): ChronicleConnectionString {
    const value = raw?.trim();
    if (!value) throw new Error('The Chronicle connection string is missing.');
    if (!/^chronicle:\/\//i.test(value)) throw new Error('The Chronicle connection string must be a single chronicle:// address.');
    let parsed: ChronicleConnectionString;
    try {
        parsed = new ChronicleConnectionString(value);
    } catch {
        throw new Error('The Chronicle connection string cannot be parsed.');
    }
    if (parsed.serverAddresses.length !== 1) throw new Error('The Chronicle connection string must name exactly one server.');
    const { host, port } = parsed.serverAddress;
    if (host.toLowerCase() !== allowed.host || port !== allowed.port) throw new Error('The Chronicle connection string names an unexpected server.');
    if (parsed.noAuthentication || (!parsed.apiKey && (!parsed.username || parsed.username === ChronicleConnectionString.DEVELOPMENT_CLIENT)))
        throw new Error('The Chronicle connection string uses development credentials or none.');
    return parsed;
}
```

- **Where to call it.** A plain host wraps the variable, as in Register the client. An Arc host calls `requireChronicleBinding(builder.configuration.Cratis?.Chronicle?.connectionString)` before `withChronicle`. `builder.configuration` holds the merged file and environment values. If code passes the connection string, check that value instead.
- **Expected outcome.** Start-up stops with one of the fixed messages, and no connection is attempted, when the value is:
  - missing or blank, or not `chronicle://` (which also covers SRV values)
  - unparsable, or listing several servers
  - pointing at another server
  - carrying development credentials or none
- **Never put the value or the parser's error in the message.** A parser error can quote the server address, and the value itself carries credentials.
- **What the parser exposes:** `serverAddress` (the first `{ host, port }`, default port `35000`), `serverAddresses` (every listed address), `isSrv` (a `chronicle+srv://` value resolved through DNS, single host only), `scheme`, `username`, `apiKey` and `noAuthentication`. The host keeps its original case, so compare it case-insensitively.
- **Several servers are allowed.** Drop the single-server and host checks, keep the scheme (allow `chronicle+srv://` when you use SRV) and credential checks, and rely on the fixture read.

## Prove the binding

`FixtureSeeded` stands for the event type that this environment's seed appended for `fixture-probe`:

```typescript
import { eventType, type IEventStore } from '@cratis/chronicle';

@eventType()
export class FixtureSeeded {}

export async function probeBinding(store: IEventStore) {
    const seeded = await store.eventLog.getForEventSourceIdAndEventTypes('fixture-probe', [FixtureSeeded]);
    return { eventStore: store.name.value, namespace: store.namespace.value, fixtureSeeded: seeded.length > 0 };
}
```

- **Plain host.** Run this against the client and configured `eventStore` from Register the client. Use independently expected coordinates. Leave the last argument out to exercise the configured resolver; pass it only if the application itself opens this namespace explicitly.

```typescript
import { setTimeout as delay } from 'node:timers/promises';

async function requireBinding(expectedStore: string, expectedNamespace: string, explicitNamespace?: string) {
    const timer = new AbortController();
    const timedOut = delay(15_000, undefined, { signal: timer.signal }).then(() => {
        throw new Error('The Chronicle binding check timed out.');
    });
    const verify = async () => {
        if (eventStore !== expectedStore) throw new Error('The Chronicle store setting is unexpected.');
        const stores = await client.getEventStores();
        if (!stores.some(name => name.value === expectedStore)) throw new Error('The expected event store does not exist.');
        const store = await client.getEventStore(eventStore, explicitNamespace);
        if (store.name.value !== expectedStore || store.namespace.value !== expectedNamespace)
            throw new Error('Chronicle resolved an unexpected store or namespace.');
        if (!(await probeBinding(store)).fixtureSeeded) throw new Error('The Chronicle fixture event is missing.');
    };
    try {
        await Promise.race([verify(), timedOut]);
    } catch (error) {
        client.dispose();
        throw error;
    } finally {
        timer.abort();
    }
}

await requireBinding('warehouse', 'Default');
```

  The deadline covers discovery, opening the store and the fixture read. Failure disposes this startup client, ending retrying connections; it does not undo server work. If the namespace must already exist, check it from a known-safe handle or operator inspection before probing it.
- **Custom resolver (plain host).** Run the same check under the authorized tenant context, for example `await runForTenant('contoso', () => requireBinding('warehouse', 'contoso'))`.
- **Arc host.** Expose the probe as an operator-only query. `ChronicleReadModels.getStore()` returns the store for the caller's resolved tenant. Call the query with a deadline for each intended authenticated tenant, using its real selection signal where required. Compare both returned names and require `fixtureSeeded`; a rejected request or shared fallback is not a tenant pass.

```typescript
import { query, readModel, roles, service } from '@cratis/arc.core';
import { ChronicleReadModels } from '@cratis/arc.chronicle';

@readModel()
@roles('operator')
export class BindingCheck {
    @query(service(ChronicleReadModels))
    static async current(models: ChronicleReadModels) {
        return probeBinding(await models.getStore());
    }
}
```

- **Cheaper presence check.** `store.eventLog.hasEventsFor('fixture-probe')` costs less, but it accepts any event.
- **Spotting misspelt tenants.** `store.getNamespaces()` lists the namespaces in the store. A namespace that should not exist points to a misspelt tenant.
- **Report** the three results with the expected names. Never report the connection string.

## Diagnostics

- **Routing logs.** Pass `logger: { log: entry => … }` in the options to receive the client's entries (`category`, `level`, `message`, `attributes`). Without it, entries go to the OpenTelemetry diagnostic logger.
- **What the client logs.** Info `Connected to Chronicle kernel` after each connect. Debug `Ensuring event store exists in kernel`, with the store name, the first time each store and namespace pair is obtained. Error `Failed getting event store`, with the store and namespace. A warning when TLS validation is skipped for a host that is not loopback.
- **Tracing.** The `getEventStore` trace span and the event-store retrieval metric carry the event store and namespace. Use them to see which namespace live traffic resolves to.
- The client's log entries do not include the connection string.

## Log a connection string safely

`toString()` returns the whole value, including user, password, `apiKey` and `certificatePassword`. So does `ChronicleOptions.connectionString`. Never log either. Render only the scheme and the addresses:

```typescript
const where = `${parsed.scheme}://${parsed.serverAddresses.map(({ host, port }) => `${host}:${port}`).join(',')}`;
```

## Not supported in this SDK

- **Configuration binding in the plain SDK.** Read `Cratis__Chronicle__ConnectionString` and `Cratis__Chronicle__EventStore` yourself, or host the application in Arc.
- **Named connection fallback.** Have the orchestrator set `Cratis__Chronicle__ConnectionString`, or read its injected variable in code. An inherited `Cratis__Chronicle__ConnectionString`, or a `connectionString` or `client` passed in code, wins over configuration.
- **Derived event store name.** Always pass the name.
- **A configuration key for the namespace in the plain SDK.** Use a constant `namespaceResolver` or an explicit namespace. In Arc, `Cratis:Arc:tenancy:resolverType` `fixed` with `fixedTenantId` pins one lowercase tenant.
- **Header, subdomain and claim resolvers in the plain SDK.** Use a custom `namespaceResolver` over `AsyncLocalStorage`, or Arc tenancy.
- **Ambiguous header rejection in the plain SDK.** There is no header resolver. Arc with tenancy configured rejects any non-label header value, comma-separated lists included.
- **Development-fallback warning and header-trust warning.** Use `requireChronicleBinding`, and configure Arc tenancy instead of the raw header.
- **Event store start-up log at info level.** Log `store.name.value` and `store.namespace.value` yourself after the start-up check.
- **Built-in health check, readiness wait or per-handle non-provisioning mode.** Use a bounded application probe for readiness; inspect existing names before opening an uncertain handle.
- **Credential-safe rendering.** Render the scheme and addresses as shown above.
