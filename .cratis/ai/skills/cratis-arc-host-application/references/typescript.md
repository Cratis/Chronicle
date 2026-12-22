<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/typescript.md -->
# Host an Arc application in TypeScript

## Contents

- Start the host
- Embed in an existing listener
- Configuration
- Authentication
- Identity details and development rosters
- Introspection and exception details
- Serve a frontend
- Observable query limits
- Rehearsals
- Run trusted host work in a scope
- Not supported in this SDK

## Start the host

Use an ESM package (`"type": "module"`), NodeNext module resolution, standard decorators and `.js` relative import specifiers. Install the server packages and generator:

```sh
npm install @cratis/arc.core @cratis/fundamentals @opentelemetry/api rxjs
npm install -D @cratis/arc.proxygenerator typescript @types/node
```

For a finite smoke query, export this read model from `features/Dispatch/Depot.ts`:

```typescript
import { query, readModel } from '@cratis/arc.core';
import { field } from '@cratis/fundamentals';

@readModel()
export class Depot {
    @field(String) name = 'East';
    @query() static activeDepots(): Depot[] { return [new Depot()]; }
}
```

Generate from the project root before compiling; exclude browser `*.proxy.ts` and TSX from the server compilation. Regenerate after changing artifact signatures; use `--check-metadata` in CI.

```sh
npx arc-proxygenerator --project "$PWD/tsconfig.json" --artifacts "$PWD/features" --output "$PWD/features" --use-proxy-file-suffix --metadata "$PWD/features/generatedMetadata.ts"
```

The Node application builder from `@cratis/arc.core` is the default: it loads configuration, discovers artifacts and owns a listener. The generated metadata and the feature folder (illustrative name `features/`) are in the same package as the entry point:

```typescript
import { ArcApplication } from '@cratis/arc.core';
import { metadata } from './features/generatedMetadata.js';

const builder = ArcApplication.createBuilder();
builder.useGeneratedMetadata(metadata);
await builder.discover(new URL('./features/', import.meta.url));
const app = await builder.build();
await app.run();
```

Compile and launch the emitted entry point. `curl http://127.0.0.1:3000/api/dispatch/active-depots` should return `data` containing `{"name":"East"}`. For a 404 check the exported class, discovery root and route conventions before changing authorization. `app.run()` waits for shutdown and handles SIGINT/SIGTERM. Use `await app.start({ host, port, https })` and `await app.stop()` if another component owns shutdown (`https` takes Node TLS options).

Register dependencies before `build()`, e.g. `builder.services.addSingleton(DepotDirectory)`; lifetimes, tokens, injection, the build-time graph check and disposal are in [typescript-services.md](typescript-services.md). Routes derive from folder and class names, so a bundled server must keep class names (for example esbuild `keepNames`) or pin namespaces and paths explicitly. Limit discovery with `builder.add(Depot)` instead of scanning, or pass `{ rootNamespace: 'Operations' }` as the second argument to `discover` to prepend a namespace. Storage and Chronicle are optional packages that add builder methods: `builder.withMongoDB(...)` (`@cratis/arc.mongodb`), `builder.withDrizzle(...)` (`@cratis/arc.drizzle`) and `builder.withChronicle(...)` (`@cratis/arc.chronicle`); `CratisApplication.createBuilder()` from `@cratis/platform` gives Arc and Chronicle in one call. Calling a method whose package is not imported fails at the call.

| Entry point | Reads `appsettings.json` and environment | Use when |
| --- | --- | --- |
| `ArcApplication.createBuilder()` from `@cratis/arc.core` | Yes | **Default**: Node application. |
| `CratisApplication.createBuilder()` from `@cratis/platform` | Yes, including `Cratis:Chronicle` | The application is event sourced. |
| `ArcApplication.createBuilder()` from `@cratis/arc.core/fetch` | No | A Fetch API runtime without a filesystem. |
| `new ArcServer(options)` | No | Low-level definitions and specs. |

## Embed in an existing listener

Mount Arc on the existing host instead of starting a second listener. For live queries, use the adapter's upgrade support; a finite HTTP query does not prove WebSocket registration. In native-principal mode, supply verified caller context to the upgrade bridge as well as HTTP.

| Host | Mount and upgrade |
| --- | --- |
| Express | Mount `cratisArc(arc)` before body parsers; reading the body first makes commands answer 400 `malformedRequest`. Express middleware does not see upgrades; call `middleware.injectWebSocket(listener, upgradeNative)` for live queries (`upgradeNative` is needed in native-principal mode; the Express HTTP callback never sees upgrades). Use `middleware.shutdown(listener)`. |
| Fastify | `app.register(cratisArc, { arc })` installs raw-body handling and upgrades. WebSockets are on unless `webSockets: false`; do not attach another handler. The registration's `native` callback covers HTTP and upgrades. Raise both Fastify's `bodyLimit` (1 MiB default; Fastify answers 413 above it) and Arc's `hosting.maxBodyBytes` when accepting larger bodies. |
| Hono on Node | Mount `cratisArc(arc)` and call `middleware.injectWebSocket(listener)` if you own the listener; retain the returned socket disposer. If starting a Hono listener, use `serveCratisArc(app, arc, { port })` to attach upgrades automatically. Edge case: when the application already owns a Hono Node WebSocket helper, pass it as `createHonoWebSockets(app, arc.server, undefined, helper)` after mounting the middleware, call only `helper.injectWebSocket(listener)`, and dispose the returned bridge before closing the listener. Supply the optional verified `native` callback to both middleware and listener setup when using native-principal mode. |
| `node:http` | Create the request listener with `createArcNodeHandler(arc.server)`. This handles HTTP, not upgrades; for WebSockets wire `attachNodeWebSockets(listener, arc.server, upgradeNative)` separately. |

Coordinate shutdown with `shutdownArcHost(arc.server, closeListener)` from `@cratis/arc.core/hosting`, or Express's wrapper above. Pass the adapter's transport-aware close/dispose callback when it provides one. Listener-only `close()` does not drain Arc participants or dispose Arc services.

## Configuration

The Node builder applies, in increasing priority: `appsettings.json` in the working directory, `appsettings.{Environment}.json`, `Cratis__` environment variables, then code options. The environment is `DOTNET_ENVIRONMENT`, then `ASPNETCORE_ENVIRONMENT`, then `NODE_ENV`. Code overrides individual nested values. Pass `configuration: false` to disable binding, or `configuration: { file, env }` to choose both explicitly. Invalid JSON or invalid known values fail setup.

| Configuration key under `Cratis:Arc` / code option | Default | Effect |
| --- | --- | --- |
| `CorrelationId:HttpHeader` / `correlationId.httpHeader` | `X-Correlation-ID` | Correlation request and response header. |
| `GeneratedApis:RoutePrefix` / `generatedApis.routePrefix` | `api` | Prefix for convention routes. |
| `GeneratedApis:SegmentsToSkipForRoute` / `generatedApis.segmentsToSkipForRoute` | `0` | Leading namespace segments removed from routes. |
| `GeneratedApis:IncludeCommandNameInRoute`, `:IncludeQueryNameInRoute` | `true` | Append the operation name to its route. |
| `GeneratedApis:EnableQueryHttpMethod` / `generatedApis.enableQueryHttpMethod` | `true` | Accept HTTP `QUERY` as well as GET. |
| `GeneratedApis:OpenApiVersion` / `generatedApis.openApiVersion` | `0.1.0` | OpenAPI `info.version`. |
| `Hosting:ApplicationUrl` / `hosting.applicationUrl` | `http://127.0.0.1:3000/` | Standalone listener URL; `app.run({ host, port })` overrides it. |
| `Hosting:MaxBodyBytes` / `hosting.maxBodyBytes` | `1048576` | Largest JSON command or `QUERY` body. |
| `ExposeExceptionDetails` / `exposeExceptionDetails` | `true` only in Development | Exception messages and stack traces in results. |
| `Introspection:Enabled` / `introspection.enabled` | `true` | Command and query catalogs and HTTP OpenAPI. |
| `Query:KeepAliveInterval` / `query.keepAliveIntervalMs` | `00:00:30` / `30000` | Idle ping for observable queries. Zero in code disables it. |
| `Tenancy:*` / `tenancy` | no tenancy group | See `cratis-arc-tenancy-typescript`. |

`Development` binds the roster flag. `environmentName` overrides the discovery environment, not exception exposure. Code-only integrations: `services` (registrations or an externally owned registry), `logger(error, correlationId)`, `authentication`, `authenticationSchemes`, `authorizationPolicies`, `nativePrincipal`, `identityDetails`, `developmentUsers`, `developmentTenants`, `environmentName`, the low-level `commands` / `queries` / `observableQueries` definition arrays, and the command and query filter arrays (`commandPipelineFilters`, `authorizationCommandFilters`, `queryPipelineFilters`, `authorizationQueryFilters`, `queryRenderers`, `readModelInterceptors` and the command hooks below).

For example, configure `generatedApis: { routePrefix: 'ops', segmentsToSkipForRoute: 1, includeCommandNameInRoute: false, includeQueryNameInRoute: false, enableQueryHttpMethod: false }` only when reproducing that contract; check for route collisions. `openApiVersion` sets the application version in the document, not its dialect.

Compose shared checks and resource handling at startup:

```typescript
builder.addAuthorizationPolicy('Dispatch', principal => principal.roles.includes('dispatcher'));
// Register the service tokens before adding filters that use them.
builder.addAuthorizationCommandFilter(DispatchAccessFilter);
builder.addQueryPipelineFilter(RecordDispatchQuery);
```

`commandResponseValueHandlers` interpret server response values; `commandContextValuesProviders` supply contextual inputs; `commandKeyResolvers` precede default key resolution; `readModelForCommandResolvers` supply marked model parameters. `commandExecutionRunner` wraps everything after global pipeline filters (validators and a `defineCommand`'s own `filters`, `provide()`, `handle()`, scopes and response processing; on the validate-only route only the validators); `commandExecutionScopes` supplies scope factories for every command. Set `commandCompensationTimeoutMs: 5000` to shorten the shared cooperative compensation deadline (default 30 s). Authorization filters run before ordinary filters; the first matching query renderer owns the result, while read-model interceptors apply to exact types on delivery.

For tenant-bound endpoints, e.g. `tenancy: { required: true, membershipClaim: 'allowed_tenants' }`, selection defaults to the tenant header; the trusted authenticated claim, not that header, proves membership. See `cratis-arc-isolate-tenant` for resolver selection.

## Authentication

Choose one boundary. `nativePrincipal: true` cannot be combined with Arc authentication handlers or `forwardedIdentity.enabled`; the build fails.

| Situation | Configure |
| --- | --- |
| Express, Fastify or Hono already authenticated the caller | `nativePrincipal: true` plus the adapter's verified `native` callback. |
| The Node server validates JWTs | `authentication: [jwtBearer({ jwksUrl, issuer, audience, algorithms })]` |
| Azure EasyAuth or a reverse proxy forwards a principal | `authentication: [microsoftIdentityPlatform()]`; only behind an ingress that strips and replaces the `x-ms-client-principal*` headers and blocks direct access. |
| AuthProxy signs the identity it forwards | `forwardedIdentity: { enabled: true, audience, keys }` (HMAC v1/v3) or `v2` (ES256 with a client certificate), bound from `Cratis:Arc:ForwardedIdentity`. It runs before the `authentication` handlers and has no unsigned fallback. Add `onBehalfOf` (`Cratis:Arc:OnBehalfOf`, off by default) to accept actor forwards; while it is off, a request with on-behalf headers fails authentication. |
| The application's own credential check | `authentication: [handler]` |

```typescript
import { ArcApplication, jwtBearer } from '@cratis/arc.core';

const builder = ArcApplication.createBuilder({
    authentication: [jwtBearer({
        jwksUrl: new URL('https://login.example.test/.well-known/jwks.json'),
        issuer: 'https://login.example.test/',
        audience: 'dispatch-api',
        algorithms: ['RS256']
    })]
});
```

`jwtBearer` requires HTTPS JWKS. `clockSkewSeconds` defaults to zero; tune `jwksTimeoutMs` (5000) and `jwksCooldownMs` (30000) for the trusted issuer. It verifies signature, issuer, audience, expiry and not-before, requires a subject, and rejects unsigned and symmetric algorithms. The token's `roles` (or `role`) claim becomes `principal.roles`; every other claim, such as a space-separated `scp`, stays in `principal.claims` and needs a named policy to be enforced.

For Microsoft Entra access tokens, pin the tenant-specific issuer and key set, never `common` or `organizations`, and use the API registration's identifier as `audience`, not the frontend client's. A valid token only authenticates a caller from the tenant: require an app role or a scope policy on every operation. Two default `jwtBearer` handlers are not a fallback between issuers, because a recognised but invalid bearer token ends the chain.

An `AuthenticationHandler` receives the Fetch `Request` and returns `{ status: AuthenticationStatus.Anonymous }` (next handler runs), `{ status: AuthenticationStatus.Authenticated, principal }` (stops the chain) or `{ status: AuthenticationStatus.Failed }` (the request ends with 401). Handlers run in listed order. A principal needs `isAuthenticated: true`, a string `id` and a `roles` array; `name`, `claims` and `scheme` are optional. With no handler nobody is authenticated and a protected operation answers 403.

`authenticationSchemes: { Verified: handler }` keeps a handler out of the default chain; select it per operation with `@authorize({ schemes: ['Verified'] })`. `X-Forwarded-*` headers and the `.cratis-identity` cookie never become a principal.

## Identity details and development rosters

`/.cratis/me` is registered when an identity details provider exists. Mark a class `@identityDetailsProvider()` and let discovery find it, or pass `identityDetails: { detailsType, provide }` in options (the option wins; two discovered providers fail at `build()`). Prefer `detailsType`, a class with `@field` declarations, over a Zod `schema`: the proxy generator turns it into a frontend class.

```typescript
import { field } from '@cratis/fundamentals';
import { identityDetailsProvider, type IdentityDetailsProvider, type Principal } from '@cratis/arc.core';

export class StaffDetails {
    @field(String) displayName!: string;
}

@identityDetailsProvider()
export class StaffDetailsProvider implements IdentityDetailsProvider {
    readonly detailsType = StaffDetails;

    async provide(principal: Principal): Promise<StaffDetails> {
        return { displayName: principal.name ?? principal.id };
    }
}
```

The provider is constructed per request with no constructor arguments; resolve collaborators with `currentServices().resolve(...)` inside `provide`. An anonymous caller never reaches it. Returning `undefined` denies entry (403). Return `new IdentityDetailsWithRoles(details, ['Reports.Viewer'])` (from `@cratis/arc.core`) to add display roles to `/.cratis/me` and its cookie; they never authorize a command or query. The `.cratis-identity` presentation cookie is capped at 4096 bytes and gains `Secure` only with a trusted secure transport context.

`/.cratis/users` and `/.cratis/tenants` return `[]` until `development: true` is set and `developmentUsers` / `developmentTenants` provider functions are supplied. Users are `{ microsoftIdentity: { identityProvider, userId, userDetails, userRoles, claims: [{ typ, val }] }, details? }`; tenants are `{ id, name }`. They are fixtures: listing a user or tenant authenticates and authorizes nothing.

## Introspection and exception details

- `introspection.enabled: false` unmaps the catalogs and OpenAPI in every environment; identity discovery is unchanged.
- `introspection.requireAuthentication` unset means anonymous in Development and authenticated elsewhere; `true` requires sign-in everywhere; `false` allows anonymous discovery everywhere.
- `introspection.roles` is a comma-separated list; any one grants access and implies authentication. Empty roles, or roles combined with `requireAuthentication: false`, fail startup.
- Without a default authentication handler or native principal, implicitly protected discovery is unmapped; explicitly requiring authentication or roles fails startup. Named schemes alone do not make discovery authenticatable. The policy covers `/.cratis/commands`, `/.cratis/queries`, `/.cratis/authorization`, `/openapi.json`, `/.cratis/identity-details/schema`, `/.cratis/context`, users and tenants, not `/.cratis/me`.
- `development: true` enables only the development rosters. It does not expose exception details, and `exposeExceptionDetails: true` does not enable the rosters.

## Serve a frontend

Pass the public directory and the single-page fallback to `app.run()` (or `runArc(server, options)`):

```typescript
await app.run({
    pathBase: '/app',
    staticFiles: { root: 'public', defaultDocument: 'home.html', contentTypes: { '.map': 'application/json' },
        wellKnown: ['security.txt'] },
    fallback: 'index.html'
});
```

`pathBase` mounts both API and assets; use an exact prefix without a trailing slash. The default document is `index.html`; fallback applies to extensionless HTML navigations, not unknown API paths. A relative `staticFiles.root` is relative to the working directory and must exist at startup. `contentTypes` adds content types by extension and `wellKnown` exposes named files under `.well-known/`. Static files and the fallback skip authentication and tenancy, so serve public assets only.

## Observable query limits

All are under `query` in code.

- Concurrency: `maxObservableSubscriptions` and `maxObservableHubConnections` (with `PerCaller` variants; set smaller per-caller budgets on internet-facing hosts) and `maxObservableHubSubscriptionsPerConnection`.
- Queues and sizes: `maxObservableInboundFrames`, `maxObservableOutboundFrames`, `maxObservablePendingEmissions`, `maxObservableInboundFrameBytes`, `maxObservableOutboundFrameBytes`.
- Transport: `allowedOrigins` (same origin by default), `observableHandshakeTimeoutMs`, `observableShutdownTimeoutMs`, `enableObservableHealth` (off by default).

Defaults: 4096 subscriptions global and per caller, 512 hub connections global and per caller, 256 subscriptions per hub connection. Each frame queue and pending-emission queue holds 256; incoming frames allow 64 KiB, outgoing 1 MiB. `maxObservableTombstones` limits retained unsubscribe records (1024). Both handshake and shutdown budgets are 10000 ms.

Example: `query: { maxObservableSubscriptionsPerCaller: 12, maxObservableHubConnectionsPerCaller: 2, allowedOrigins: ['https://dispatch.example.test'], observableEmissionGuards: [DispatchGuard], enableObservableHealth: true }`. Register guard tokens as scoped services; each guard checks each rendered delivery, including current-value snapshots. Health is caller-scoped at `/.cratis/queries/health`; do not expose it as anonymous infrastructure metrics.

Use `cratis-arc-diagnose-live-query` if snapshots work but live subscriptions fail.

## Rehearsals

Declare a rehearsal with the `rehearsals: [{ name: 'Staging', grants, suspends }]` option or `builder.addRehearsal('Staging', preset)`; a request selects it with `x-cratis-rehearsal`. Its configuration lives at `rehearsals:<Name>:<key>` and falls back to production key by key. An integration that talks to another system in a rehearsal must read it per rehearsal, or a rehearsal request reaches production: read values with `new RehearsalConfiguration(settings).section('PartnerApi', rehearsal)`, and keep a client per rehearsal with `new RehearsalInstances(rehearsal => new PartnerClient(...))`, using `instances.current` in request code and `instances.for(name)` elsewhere.

## Run trusted host work in a scope

Verify the caller and authorize the work before creating `const scope = server.services.createScope(context)`. This captures the execution context at scope creation. Run trusted work with `server.runInScope(scope, callback, options)`; per-call options are only `correlationId` (a valid UUID) and `signal` (an extra abort signal linked to the scope's signal). Dispose the caller-owned scope after the work settles. Scope creation and `runInScope` are not authentication or authorization. Never build a trusted principal from unverified request values.

## Not supported in this SDK

- No port-bound endpoint groups, group capability gates or controller-registration switch. Use separate listeners/apps with explicit artifact sets and enforce policy on each operation.
- No built-in session/workload/personal-token stores. Signed forwarding (`forwardedIdentity`), on-behalf assertions (`onBehalfOf`) and availability gates (`availability`, `@available.*`) are host options. Verify other credentials in a trusted integration before supplying native context. Unsigned EasyAuth headers are not signed assertions.
- No independent identity-discovery toggle or cookie security override. Restrict discovery by role or at ingress; use a secure backend transport for secure cookies.
- No directory browsing switch, OpenAPI dialect selector, explorer display-name formatter or embedded event model viewer. Serve deliberately public files; use external documentation tooling for other formats or viewers.
- No general header/query/response-size, HTTP worker, queue, retry or request-timeout settings in Arc hosting. Enforce these on the surrounding Node listener or gateway. Live-query budgets are not general HTTP limits.
- No host validation-severity ceiling, read-protection rollout/sampling controls, serializer-context list or calendar time-zone setting. Enforce application decisions in validators/policies, declare wire fields explicitly and pass time zones in domain logic.
- No native graph projection integration or Arc MCP exposure. Use a separately supported service for those surfaces; do not automatically export HTTP operations as tools.
