<!-- cratis-ai-managed: skills/cratis-arc-isolate-tenant/references/typescript.md -->
# Resolve and verify tenant scope in Node

This reference is the Node isolation checklist. When `cratis-arc-tenancy-typescript` is installed it owns the full server setup (deployment settings, subscription lifetime, rejection shapes, Chronicle and MongoDB alignment), and `cratis-arc-storage-typescript` owns MongoDB and Drizzle connections.

## Admit a request

Configure the Arc server, not the browser. Names are illustrative. In this Fetch host, `authenticateSession` is application code: it verifies the session and returns an Arc `Principal` or `undefined`. For a verified member its result might be `{ id: 'operator7', roles: [], isAuthenticated: true, claims: { memberships: 'north,south' } }`.

```typescript
import { ArcServer, TenantResolverType as Source } from '@cratis/arc.core';

const server = new ArcServer({
    commands, queries, // application operation definitions
    nativePrincipal: true,
    tenancy: { required: true, membershipClaim: 'memberships' }
});
// Inside the host's request handler:
return server.handle(request, { principal: await authenticateSession(request) });
```

With this configuration, `x-cratis-tenant-id: north` selects `north`; use the header when callers switch among their memberships per request. When the identity provider assigns the active tenant, add `resolverType: Source.Claim` to select from its `tenant_id` claim and keep `membershipClaim` on a separate grants claim. Absent selection is 400. Membership requires an **own string claim on an authenticated principal**: Arc splits on commas, trims and lowercases each grant and compares whole IDs. Missing claim, arrays and nonmembers give 403. Without `required`, absence skips membership; without `membershipClaim`, selection alone is not authorization. Do not combine native principal mode with Arc authentication handlers. Supply verified identity on observable connections too.

Configured built-in sources lowercase the first nonempty selection and require a DNS label (1–63 ASCII letters/digits/internal hyphens; no trimming). Invalid selection is 400, not a reason to try the next source. **Omitting `tenancy` altogether reads the raw header**, not the validated built-in path. `required` checks presence, not whether the selected string is `default`. On a named-tenant-only host exclude reserved IDs from authoritative grants, or deny them explicitly in admission filters.

## Choose another selector only if needed

Apply these option fragments inside `tenancy`, retaining `required` and `membershipClaim` for built-ins:

| Contract | Fragment | Behaviour |
|---|---|---|
| Custom header | `httpHeader: 'x-dispatch-tenant'` | Changes the header for selection and subdomain fallback. Use a valid HTTP field name. |
| URL parameter | `resolverType: Source.Query, queryParameter: 'yard'` | Reads the first value; default name `tenantId`. |
| Verified identity assigns one active tenant | `resolverType: Source.Claim, claimType: 'yard'` | Reads an own string on the authenticated principal; default `tenant_id`. Present nonstring gives 400. |
| Tenant hosts | `resolverType: Source.Subdomain, baseDomain: 'dispatch.example'` | `north.dispatch.example` selects `north` from verified adapter `authority`, never raw Host/forwarded headers. Pass `{ principal, authority: verifiedHostname }` as native context. Missing authority or nonmatching host falls back to the header. |
| No fallback allowed | `sources: [Source.Subdomain], baseDomain: 'dispatch.example'` | Explicit source lists have no implicit header fallback. |
| Deployment-bound | `resolverType: Source.Fixed, fixedTenantId: 'north'` | Independent of caller. Defaults to `development`. |
| Local development | `resolverType: Source.Development` | Same fixed ID and override as Fixed; **does not check the environment**. Select only in local configuration. |
| Multiple client contracts | `sources: [Source.Claim, Source.Header]` | First nonempty source wins; apply the same admission rule regardless of source. |

Server setup rejects combining `sources` and `resolverType`, empty lists, duplicates and unknown sources. Query and claim option names (including membership) must match `^[a-zA-Z][a-zA-Z0-9_-]{0,63}$`; fixed IDs must already be normalized. Subdomain selection requires a lowercase valid base domain (at least two DNS labels, at most 253 characters, not IPv4); exactly one additional label selects a tenant.

**Custom source:** `tenancy: { resolve: async (request, principal) => admittedTenant(request, principal) }`. The application function may also be synchronous. Its string or `undefined` is final: Arc bypasses normalization, required selection **and membership checks**. Use only with independent admission; never return a raw caller value. For policy-backed grants register both `authorizationCommandFilters: [DispatchCommandGate]` and `authorizationQueryFilters: [DispatchQueryGate]` with their services. Check `context.principal` and `context.tenantId` in `onExecution(context)` / `onPerform(context)`; return a denying command/query result on failure, continue only on positive authorization. Ordinary validation is too late for admission.

## Use the admitted tenant

Read `context.tenantId` in handlers (or `currentContext()?.tenantId` from `@cratis/arc.core` within execution). Absence is `undefined`, not a named tenant. Resolve tenant-dependent services inside the operation; never cache a tenant-specific handle on a singleton.

- **MongoDB:** `database: 'dispatch'` maps `north` to `dispatch+north` and `default` to `dispatch`. Override with e.g. `databaseNameResolver: tenant => 'yard_' + tenant`. Missing tenant fails.
- **Drizzle:** `databaseFactory: tenant => pools.forTenant(tenant)` returns the application's tenant-specific connection (sync or async); `database` instead serves only `default`. Configure exactly one. Missing tenant fails. Both MongoDB and Drizzle lowercase the lookup ID.
- **Chronicle:** the namespace is the execution tenant **as supplied**, or Chronicle's `Default` when absent; `default` is distinct. Reactor-triggered commands carry the delivering namespace. For connection setup use `cratis-arc-connect-storage`.
- **Background work:** outside request execution, authorize the job against a trusted directory first, then e.g. `await server.executeCommand(commandName, input, { ...jobContext, tenantId: authorizedTenant })`. Supply a fresh execution context per job; direct dispatch does not perform HTTP selection or membership checks.
- **Development chooser:** local server options `environmentName: 'Development', development: true, developmentTenants: () => [{ id: 'north', name: 'North yard' }]`. `/.cratis/tenants` lists entries; a provider can take an execution context and return a promise, or configure an array of providers. The directory does not grant membership.

Through HTTP, try missing selection, reserved `default`, a nonmember and a missing grant on **both** a command and a query; assert no business handler or store access on rejection. Then write different destinations for ticket 42 in two named tenants and read both concurrently. Verify destinations and physical storage targets, including observable reads if used.

## Not supported in this SDK

- No ingress-verification declaration or duplicate-header-preservation requirement. Reject duplicate tenant headers before host normalization at trusted ingress; keep runtime admission.
- No strict-validator-membership switch or built-in membership evaluator interface. Use the membership claim or authorization filters on both pipelines, not suppressible validation.
- No tenant override on `server.runInScope(scope, callback, options)`: it borrows a service scope. Dispatch with the authorized job context instead of rebinding an active scope.
