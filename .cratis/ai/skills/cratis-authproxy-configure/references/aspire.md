<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/aspire.md -->
# AuthProxy in an Aspire AppHost

## Contents

- Add the proxy
- Pair the backend
- Sign-in providers
- Admission
- Tenant resolution
- Services, hosts and paths
- Sessions and operations
- Settings without a method
- Anti-patterns

## Add the proxy

Reference the `Cratis.AuthProxy.Aspire` package in the AppHost project. Its methods write the same `Cratis:AuthProxy` settings as environment variables, so every rule in the other references applies unchanged.

```csharp
var authproxy = builder.AddAuthProxy("authproxy")
    .WithHttpEndpoint(port: 8080)
    .WithOidcProvider(
        "Microsoft",
        OidcProviderType.Microsoft,
        authority: "https://login.microsoftonline.com/<tenant-id>/v2.0",
        clientId: clientId,
        clientSecret: clientSecret)
    .WithSpecifiedTenantResolution("acme")
    .WithBackend("main", api)
    .WithSignedForwardingTo(api)
    .WithFrontend("main", web);
```

- `AddAuthProxy(name, tag)` runs the `cratis/authproxy` container image. `tag` defaults to `latest`; pin a version for anything that is deployed.
- `"main"` is the service name. `WithBackend` and `WithFrontend` with the same name form one service.
- Both take an optional `endpointName`, default `"http"`, that selects the endpoint of the target resource.
- During a local run, unless `Ingress:Mode` or `Ingress:TrustedProxies` is already set, the AppHost sets `Ingress:Mode` to `TrustAny`, so the proxy trusts forwarded headers from any peer. A published deployment declares its own with `WithTrustedProxies`.

## Pair the backend

`WithSignedForwardingTo(api)` is the default for an Arc backend. It is a separate call; `WithBackend` does not imply it.

- It configures both sides: the proxy signs the identity it forwards, and the backend resource is set to trust forwarded identity and to accept only signed identity from this proxy.
- **Local run:** the AppHost generates a fresh key on every run. The run also selects the proxy's `LocalDevelopment` profile so the hop may use plain HTTP.
- **Publish:** no key is generated. Pass a secret parameter, provisioned with a base64-encoded, freshly generated 32-byte key, one per backend:

```csharp
var apiSigningKey = builder.AddParameter("api-signing-key", secret: true);

authproxy
    .WithBackend("main", api)
    .WithSignedForwardingTo(api, signingKey: apiSigningKey);
```

- Publishing without `signingKey` fails when the AppHost builds. A parameter that is not marked `secret: true` is refused.
- A published deployment also needs an HTTPS backend URL and a backend client certificate. See [operations.md](operations.md).
- A paired backend accepts no unsigned identity. Tools that switch identity by sending unsigned headers do not work against it; sign in through the proxy instead.

## Sign-in providers

| Method | Use for |
|---|---|
| `WithOidcProvider(name, type, authority, clientId, clientSecret, scopes?)` | A provider with OpenID Connect discovery. `type` is `OidcProviderType.Microsoft`, `Google` or `Custom`. |
| `WithOAuthProvider(name, type, authorizationEndpoint, tokenEndpoint, userInformationEndpoint, clientId, clientSecret, scopes?, claimMappings?, ...)` | A provider without discovery, such as GitHub (`OidcProviderType.GitHub`). |

Call once per provider. Several providers give the provider-selection page. Pass client secrets from secret parameters or user secrets, not string literals. See [sign-in-providers.md](sign-in-providers.md).

## Admission

| Method | Effect |
|---|---|
| `WithRequiredClaim(claim, anyOf...)` | A root requirement that applies to every service. |
| `WithRequiredClaimForService(serviceName, claim, anyOf...)` | An additional requirement for one service. |
| `WithIdentityVerification(serviceName, mode, timeout?)` | `IdentityVerificationMode.Required` (the default when not called) or `BestEffort`. |
| `WithBackend(serviceName, resource, resolveIdentityDetails: false)` | The service has no `/.cratis/me`. |
| `WithAnonymousPaths(serviceName, paths...)` | Paths served without a session. Calls accumulate. |
| `WithCapabilityOnlyAdmission(verifierUrl, ...)` | Hide the deployment until a capability is presented. |

```csharp
authproxy.WithRequiredClaim("urn:github:organization", "Acme");
```

See [admission.md](admission.md).

## Tenant resolution

Strategies run in the order they are added.

| Method | Strategy |
|---|---|
| `WithSpecifiedTenantResolution(tenantId)` | `Specified` |
| `WithHostTenantResolution()` | `Host` |
| `WithSubHostTenantResolution()` | `SubHost` |
| `WithClaimTenantResolution(claimType?)` | `Claim` |
| `WithRouteTenantResolution(pattern)` | `Route` |
| `WithSelectionTenantResolution(resource, route)` or `(tenantsEndpoint)` | `Selection` |
| `WithDefaultTenantResolution(tenantId)` | `Default` |
| `WithTenantVerification(resource, routeTemplate)` or `(urlTemplate)` | Tenant verification, with `{tenantId}` in the template. |

- Prefer the overloads that take a resource: the endpoint address is resolved by Aspire, and a selectable-tenants endpoint on a paired backend is signed automatically.
- `WithSubHostTenantResolution()` adds the strategy without its `ParentHost` option, and without that option the strategy resolves nothing. Supply it as an environment variable, where the index is the strategy's position in the order added:

```csharp
authproxy
    .WithSubHostTenantResolution()
    .WithEnvironment("Cratis__AuthProxy__TenantResolutions__0__Options__ParentHost", "example.com");
```

- The tenant registry (`Tenants`) that `Host`, `Claim` and `Route` read has no method. Supply it as configuration.

See [tenant-resolution.md](tenant-resolution.md).

## Services, hosts and paths

| Method | Effect |
|---|---|
| `WithHosts(serviceName, hosts...)` | Routes those hosts to the service. Calls append. |
| `WithPathPrefix(serviceName, pathPrefix, stripPathPrefix: false)` | Routes a path prefix to the service. |
| `WithSessionCookieDomain(domain)` | One sign-in for every host under the domain. |
| `WithSignInCallbackHost(host)` | Runs every sign-in handshake on one host. Requires the session cookie domain. |
| `WithActivityTimeout(timeout)`, `WithServiceActivityTimeout(serviceName, timeout)` | The idle limit for every service, or for one. The service value wins. |

See [services-and-routing.md](services-and-routing.md). Role authorities (`WithRoleAuthority`) are in [role-authorities.md](role-authorities.md).

## Sessions and operations

| Method | Effect |
|---|---|
| `WithFreshAuthentication(serviceName, path, maxAge?, prefix: false, methods...)` | Requires a recent sign-in for a path. |
| `WithoutIdentityDetailsCookie()` | Stops writing the readable `.cratis-identity` cookie. |
| `WithSessionTerminationOnIdentityDenial()` | A refusal from `/.cratis/me` also ends the proxy session. |
| `WithTrustedProxies(addressesOrCidrs...)`, `WithForwardLimit(hops)` | Declares the ingress in front of the proxy. |
| `WithManagementListener(port, ...)` | Enables the health endpoints on a private port. |
| `WithRequiredTlsOnIdentityHops()` | Requires HTTPS on every hop that carries identity. |

See [sessions-and-logout.md](sessions-and-logout.md) and [operations.md](operations.md).

## Settings without a method

Any setting can be written directly with its environment-variable name, which is the configuration path with `__` between segments:

```csharp
authproxy.WithEnvironment("Cratis__AuthProxy__Session__Lifetime", "08:00:00");
```

Use this for the data protection store, `PagesPath`, `DeniedPaths`, `ForwardedPaths`, session lifetimes and anything else the tables above do not list.

## Anti-patterns

- `WithBackend` without `WithSignedForwardingTo` for an Arc backend. The backend then cannot tell the proxy from any other caller on its network.
- Publishing with a signing key that is not a secret parameter, or reusing one key for several backends.
- `WithSubHostTenantResolution()` with no `ParentHost`.
- Hand-writing environment variables for something a method already covers.
- A literal client secret in the AppHost source.
