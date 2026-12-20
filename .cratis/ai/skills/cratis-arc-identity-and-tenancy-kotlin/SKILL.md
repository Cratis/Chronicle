---
name: cratis-arc-identity-and-tenancy-kotlin
description: Use when authenticating JVM Arc callers, serving identity details, resolving request tenants or accepting trusted platform identity. Not for routing storage or configuring non-JVM hosts.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-identity-and-tenancy-kotlin/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Resolve identity and tenancy in JVM Arc

Authentication establishes who called. Tenant resolution selects a candidate data boundary; it does not prove membership. Authorization decides whether the principal may run an operation. An identity-details response describes the caller to a client; it does not grant access to other endpoints.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Default path for a tenant-scoped service

1. Authenticate at the host with Spring Security. Arc snapshots the principal before asynchronous work and strips the `ROLE_` prefix from role authorities. Without Spring Security it captures the servlet principal. Do not read thread-local security state after suspension. Add an Arc credential handler only for a credential the host cannot verify, and then also accept the host principal (see Host principal under handlers).
2. Accept the standard tenant header, require a selection and register a tenant access evaluator that denies unless the captured principal is authenticated and entitled to the selected tenant. Leave platform headers disabled.
3. Rely on the secure default: every command and query requires an authenticated caller unless it is declared anonymous. Declare anonymous access only for genuinely public operations, and add role, policy or scheme requirements where membership matters. Register one identity-details provider only if clients need the current user's details; return only fields safe for the client to read.
4. Pass the authorized tenant to a tenant-aware store. Arc supplies the resolved tenant on the command and query context; it does not open an ambient tenant scope around handlers, and a command handler cannot receive that context. Ordinary repository injection does not isolate data. Test two tenants against real stores, including a caller attempting to select the other tenant. See `cratis-arc-spring-data-kotlin` for storage routing; Chronicle namespace selection is a separate decision.

## Authentication and identity catalog

- **Ordered credential handlers** — add one when the host needs a custom credential format. Handlers of every JVM language form one chain in host order and run after host authentication and before tenant resolution. Inspect immutable case-insensitive headers (first or all values), cookies, captured principal and the raw tenant-header value, which is not yet access-checked; keep credential verification nonblocking. Adding the first handler changes every existing caller: protected operations then accept only a principal the chain returns (or a verified forwarded identity, which skips the chain), so a caller the host already authenticated gets 401 unless a handler accepts it.
- **Host principal under handlers** — when host-authenticated and custom-credential callers must both work, register a last handler that returns success with the captured host principal when it is authenticated, and keep the custom handler earlier so a presented but rejected custom credential still fails. Test host-only, custom-only and rejected submissions on protected and anonymous operations.
- **Anonymous built-in routes** — once any handler exists, Arc still leaves `GET /.cratis/commands`, `/.cratis/queries`, `/.cratis/users`, `/.cratis/tenants` and the identity-details schema anonymous; with no handlers the host principal is used unchanged.
- **Observable query connections** — the shared streaming connection accepts anonymous callers, but every subscription runs its own query's authorization, and one denied subscription does not disturb the others. The query health snapshot requires authentication once any handler exists.
- **Authentication service replacement** — supply the whole service only when the application owns every credential decision; it bypasses the ordered handler chain.
- **Anonymous result** — decline unrecognized credentials so the next handler can try.
- **Failure result** — stop on recognized but rejected credentials; one or more private reasons yield a generic public 401 on protected operations. On an operation declared anonymous the request still runs, and the rejection does not clear the host identity: it runs as the principal the host captured, which is anonymous only when the host authenticated nobody.
- **Success result** — stop with the verified principal: id, name, authentication status, roles, typed claim values and optional authentication scheme.
- **Secure default** — an operation with no declaration still requires an authenticated caller.
- **Authorization requirement** — require an authenticated caller explicitly. Optionally require a registered named policy, any one allowed role and any one allowed scheme (case-insensitive); all configured checks must pass. See `cratis-arc-authorize-request` for operation policies.
- **Named policy** — register a decision over the principal under the name the requirement references; a missing policy denies. A command denial returns the policy's reason (or Arc's built-in denial message) to the caller in the result's authorization-failure reason, so never put secrets or internals in it; a query denial carries no reason.
- **Role declaration** — use the role shorthand when membership is the only extra requirement; repeated declarations on one target combine.
- **Anonymous declaration** — explicitly allow public access. Operation metadata replaces the class default rather than merging. Combining it with a requirement on the same class or operation, or repeating it on both, stops code generation.
- **Failure statuses** — rejected credentials return a generic 401. Once any handler exists, a call to a protected operation whose chain produced no principal also returns 401 before the pipeline, even when the host authenticated the caller; with no handlers it reaches authorization and returns 403. A denied authenticated principal returns 403 with the result envelope.
- **Identity details** — supply a public, top-level, concrete, non-generic details type from a public provider or a public typed factory; code generation exports it to clients and fails with `ARCKSP0307` for an erased, wildcard, generic, nested, non-public or unsupported type. The provider receives id, name and claims; it returns an authorization decision and details; multiple providers fail startup.
- **Tenant in identity details** — the claims keep every tenant membership in order and the selected tenant is appended only when that exact claim is absent, so the provider cannot tell which tenant was selected. Keep details tenant-independent; serve tenant-specific permissions from an authorized query that reads the resolved tenant from its context. Never infer the tenant from the first membership claim.
- **`GET /.cratis/me`** — available with a provider. After tenant checks, unauthenticated requests return 401 and provider denial returns 403. Success returns id, name, authentication and authorization flags, roles and details.
- **`GET /.cratis/identity-details/schema`** — read the details schema for tooling; without a provider the schema is an empty object.
- **`.cratis-identity`** — client-readable Base64 cache of the successful response, path `/`, SameSite Lax. Never use as credentials; it is excluded from handler cookie input.
- **`cratis.arc.identity-cookie-secure-policy`** — `auto` sets Secure on HTTPS or outside dev/development/local profiles; `always` forces Secure; `never` is for explicitly accepted local risk only.
- **Development users** — list principals with optional details for development tooling at `GET /.cratis/users`; aggregation keeps the first entry for each principal id and no provider yields an empty array. Not credential validation; keep providers out of production.

## Tenant catalog

Configuration keys below share the `cratis.arc` prefix.

- **`tenancy.resolvers`** — ordered strategies; first nonblank result wins. The default is `header`. Startup fails on an empty or duplicated list or a blank option for a selected strategy.
- **`header` / `tenancy.header-name`** — select from a case-insensitive request header; if unset use `tenant-header`, normally `x-cratis-tenant-id`.
- **`query` / `tenancy.query-parameter-name`** — use an exact query parameter name (normally `tenantId`) when the caller cannot send a header.
- **`claim` / `tenancy.claim-type`** — select from a typed claim (normally `tenant_id`) when identity supplies the tenant.
- **`subdomain` / `tenancy.base-domain`** — accept one tenant label before a valid multi-label DNS base; otherwise try the configured header. Secure both input paths.
- **`fixed` / `tenancy.fixed-tenant-id`** — always select one configured id (normally `development`); use for intentional single-tenant routing only.
- **`development`** — alias for fixed resolution, not production membership enforcement.
- **Custom resolver** — implement selection from explicit headers, query parameters, host, claims and principal when the standard strategies cannot express the mapping; return no tenant to decline. It replaces the configured strategies, so compose the standard resolvers explicitly and pair it with your own access evaluator.
- **`tenancy.required`** — normally optional; enable to reject unresolved command, query, observable and identity requests with 400.
- **`tenancy.constrain-to-authenticated-claims`** — enabled by default. For authenticated callers with nonblank membership claims, reject a mismatched selection except for fixed/development selection. Anonymous callers and callers without memberships pass this check; disabling it removes even the mismatch check.
- **Access evaluator** — replace the default with an explicit membership decision; denial of a resolved tenant returns 403. It runs for every request that resolved a tenant, anonymous operations and fixed selection included. Test missing membership as well as mismatched membership.
- **Tenant on the operation context** — read the resolved tenant and principal from the command or query context in validators, filters and execution scopes; a query operation can also declare the query context as a parameter. A command handler has no such parameter; tenant-routed command storage goes through the Spring Data integration's contextual resolvers. An unresolved optional tenant is absent.
- **Well-known tenant ids** — not-set, default and development values exist for infrastructure; never treat them as proof of selection.
- **Ambient scope** — install an already resolved tenant around a unit of work; nested scopes shadow then restore, including across suspension and dispatcher switches. The tenant travels as a coroutine context element, which you can also attach directly when creating a coroutine scope for background work. Establish a scope explicitly for background work.
- **Ambient lookup** — read the nearest tenant, or choose the lookup returning a not-set sentinel rather than null. Neither lookup authorizes access.
- **Blocking bridge** — use a scoped thread bridge only from ordinary blocking work, never inside an active coroutine. Command and query handlers of every JVM language already run inside one, so never open the bridge there; pass the tenant to the store explicitly.
- **Development tenants** — list tenant ids and names for tooling at `GET /.cratis/tenants`; aggregation keeps the first entry per id. Listing is neither request resolution nor authorization.
- **Roster aggregation** — coroutine providers come first, then `CompletionStage` providers, each in host order, so a coroutine provider wins for a shared id. Build the user or tenant aggregator yourself only when tests or tooling need the composed roster in process; it offers suspending, `CompletionStage` and blocking reads. Arc builds its own for the routes.

## Trusted ingress catalog

- **`cratis.arc.forwarded-identity.enabled` (v1/v3) or `cratis.arc.forwarded-identity.v2.enabled`** — off by default. Verifies the identity AuthProxy signs and forwards; there is no unsigned fallback, so headers that fail verification add no identity and the request is handled as without them. Startup fails when `cratis.arc.platform-identity.enabled` is also on. v2 needs `client-certificate.required=true` with its authorities and DNS names, exactly one `ForwardedCallerPersonDirectory` bean, and a `ForwardedIdentityNonceStore` bean (or `v2.process-local-nonce-store=true` for a single process). A verified forwarded principal skips the credential-handler chain. In an application-owned Spring Security chain, add the `arcForwardedIdentityAuthenticationFilter` bean before `AnonymousAuthenticationFilter`.
- **`cratis.arc.on-behalf-of.enabled`** — off by default; until it is on, an on-behalf forward gets no identity. Requires `issuer`, `audience` and RSA public `signing-keys` of at least 2048 bits (startup fails otherwise). The principal is the represented user; `ArcPrincipal.actor` is who acts, and the actor's roles never authorize. An assertion for another tenant than the request's tenant header is refused.
- **`cratis.arc.platform-identity.enabled`** — off by default. Enable only with Spring Security behind authenticated ingress that strips caller-supplied identity headers, rewrites them from verified credentials and blocks direct backend access. Base64 is not a signature.
- **Trust evaluator** — default denies all submissions. Check the actual deployment boundary on each submission; do not infer trust from forwarded headers or unverified rewritten addresses.
- **Filter chain** — without an application chain the bridge requires authentication on every route and retains CSRF protection. In an existing chain opt in after existing authentication and before anonymous authentication. Keep standalone servlet filter registration disabled. Replacing the provided credential converter makes the application responsible for equivalent validation.
- **Header submission** — send `x-ms-client-principal`, `x-ms-client-principal-id` and `x-ms-client-principal-name` exactly once each or omit all three. Malformed, partial, repeated or untrusted submissions fail with generic 401. Valid submissions never displace an authenticated non-anonymous identity; the resulting identity is request-scoped, not session state, and carries the scheme `MicrosoftIdentityPlatform`.
- **Principal envelope** — canonical standard Base64 of UTF-8 JSON, at most 32,768 encoded characters and 24,576 decoded bytes. Use required `userDetails` for display name; optional fields are `identityProvider`, `userId`, `claims` and `userRoles`. The separate id header controls subject identity, not the payload's `userId`.
- **Claims and roles** — use at most 128 distinct type/value pairs (`typ`, `val`, both strings) and 64 effective roles; duplicate `userRoles` entries are rejected. Role claims (`http://schemas.microsoft.com/ws/2008/06/identity/claims/role`) also contribute roles, and `userRoles` are appended as role claims. Strings are limited to 2,048 UTF-16 units with no control characters; the id, name header, `userDetails` and claim types must also be nonblank. Reject duplicate keys, unknown fields and trailing JSON; never log headers, raw claims or cache cookies.
- **Reserved claims** — payload `sub`, name-identifier (`http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier`) and provider (`urn:cratis:arc:identity:provider`, any case) claims are discarded. Arc sets `sub` and name-identifier from the id header, appends `userDetails` to the name claim (`http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name`) and sets the provider claim from a nonblank `identityProvider`. The name header is validated but never becomes the display name.
- **Parser limits** — JSON nesting depth 4, at most 2,048 tokens, property names up to 256 characters and numbers up to 32 characters, using a private parser that ignores application JSON settings. Every failure surfaces only as the generic 401.

## Verify

- **Resolver selection** — operation scenarios can resolve the tenant from a sample request (see Testing in your language reference). That runs only the resolver: required selection, the claim constraint and the access evaluator do not run there.
- **Membership at the HTTP boundary** — through a running host, send the tenant header as a member, a non-member, a holder of another tenant's membership and an anonymous caller, then omit it while selection is required; with a deny-by-default evaluator expect success, three 403s and a 400.
- **Credentials** — exercise anonymous, accepted and rejected credentials. With handlers, cover host-only, custom-only and rejected submissions on protected and anonymous operations. A successful identity-details response is not proof of authentication.
- **Identity details** — the build reports no `ARCKSP0307`, the generated client contains the details type, and a caller with several tenant memberships gets the same details whichever tenant it selects.
- **Isolation** — propagate the tenant across a dispatcher switch and test two tenants against real stores, including a cross-tenant attempt.
- **Platform identity** — spoofed and direct submissions fail, legitimate ingress succeeds, CSRF stays enforced and the filter runs once.
- Run the application's `./gradlew build` and real storage and ingress checks.
