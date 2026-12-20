<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-identity.md -->
# Authentication and identity in a C# Arc host

## Contents

- The model
- ASP.NET Core host
- Self-hosted listener
- Forwarded identity
- Claims on a forwarded principal
- Identity details
- Development users and tenants
- Simulate a user locally
- Read the caller in code
- Avoid

## The model

Three separate things, in this order:

1. **Authentication** establishes a `ClaimsPrincipal` for the request. The host owns this; Arc does not infer a scheme.
2. **Identity details** enrich what the frontend shows for that principal, served at `/.cratis/me`.
3. **Authorization** decides per command or query; the `cratis-arc-authorize-request` skill teaches it.

## ASP.NET Core host

Use ASP.NET Core authentication schemes (JWT bearer, cookies, OpenID Connect, or the forwarded-header scheme below) and put the middleware before Arc:

```csharp
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseCratisArc();
app.Run();
```

Behind Azure App Service or Container Apps authentication, or Cratis AuthProxy, register the scheme that rebuilds the principal from the `x-ms-client-principal`, `x-ms-client-principal-id` and `x-ms-client-principal-name` headers:

```csharp
using Cratis.Arc.Identity;

builder.AddCratisArc(options => options.TrustForwardedIdentityHeaders = true);
builder.Services.AddMicrosoftIdentityPlatformIdentityAuthentication();
builder.Services.AddAuthorization();
```

The scheme is named `MicrosoftIdentityPlatform`; pass a string to use another name. `AddCratis()` registers this scheme for you, but it stays inert until the trust option is on.

When the host validates JWT bearer tokens itself, keep the token's own claim names and tell ASP.NET Core which of them carry the name and the roles:

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Authentication:Authority"];
        options.Audience = builder.Configuration["Authentication:Audience"];
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "preferred_username";
        options.TokenValidationParameters.RoleClaimType = "roles";
    });
```

- The two claim names are examples: use the names in the tokens your issuer sends.
- Role checks ask the principal whether it is in a role, and that answer uses `RoleClaimType`. When it does not name the claim that carries the roles, every role requirement fails for every caller.
- `MapInboundClaims = false` keeps `sub` as `sub`, which is the claim Arc reads as the identity id for identity details. With the mapping on, ASP.NET Core renames `sub` and that id becomes `unknown`.

## Self-hosted listener

`ArcApplication` hosts discover `IAuthenticationHandler` implementations and try them in turn. Do not rely on their order; make each handler's applicability unambiguous.

| Result | Meaning |
| --- | --- |
| `AuthenticationResult.Anonymous` | This handler does not apply; the next one is tried. |
| `AuthenticationResult.Succeeded(principal)` | Stops the sequence and sets the request principal. |
| `AuthenticationResult.Failed(reason)` | Stops the sequence without authenticating. |

```csharp
using Cratis.Arc.Authentication;
using Cratis.Arc.Http;

public class BearerTokenAuthenticationHandler(ITokenValidator validator) : IAuthenticationHandler
{
    public async Task<AuthenticationResult> HandleAuthentication(IHttpRequestContext context)
    {
        if (!context.Headers.TryGetValue("Authorization", out var header) ||
            !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticationResult.Anonymous;
        }

        var principal = await validator.Validate(header["Bearer ".Length..].Trim());
        return principal?.Identity?.IsAuthenticated == true
            ? AuthenticationResult.Succeeded(principal)
            : AuthenticationResult.Failed("Invalid credentials");
    }
}
```

`ITokenValidator` is application-owned: it must verify signature, issuer, audience and lifetime. Decoding a token is not validating it.

- With handlers present, a protected endpoint returns 401 when none succeeds and 403 when the caller lacks a required role.
- Handlers also run on anonymous endpoints, so a signed-in caller is still known there. Override `AppliesToAnonymousEndpoints` to return `false` to skip a handler on those endpoints, or check `context.AllowsAnonymous()` inside the handler.
- With no handlers, an endpoint that requires authentication throws `AuthenticationRequiredWithoutHandlers` instead of serving.
- The built-in `MicrosoftIdentityPlatformAuthenticationHandler` reads the same three forwarded headers and returns `Anonymous` until `TrustForwardedIdentityHeaders` is on. A custom handler that reads forwarded headers must check that option itself.

## Forwarded identity

| Mode | Enable | Use when |
| --- | --- | --- |
| Unsigned headers | `TrustForwardedIdentityHeaders` | The ingress authenticates callers, strips caller-supplied identity headers, writes its own, and the backend cannot be reached around it. Base64 is not a signature. |
| Signed forwarding | `TrustForwardedIdentityHeaders` and `ForwardedIdentity:Enabled`, with `Audience` and 1 to 8 `Keys` (`KeyId`, `SecretBase64` of 32 random bytes) | The ingress can sign what it forwards. Unsigned forwards then establish no identity. Provision secrets through a secret provider. Optionally require the forwarding peer's client certificate with `ForwardedIdentity:ClientCertificate`. |
| Acting on behalf of | `OnBehalfOf:Enabled` with `Issuer`, `Audience`, `SigningKeys` | Support staff or an agent acts for a user. The represented user supplies roles; the actor is kept for audit, and with Chronicle is recorded as the cause of the events. |
| Verified callers | `arc.WithVerifiedCallers(...)` | Agents and machine callers on a dedicated port; see `cratis-arc-expose-mcp-operation`. |

Signed envelopes are accepted from 60 seconds in the past to 30 seconds ahead, so keep node and ingress clocks synchronized. Each nonce is accepted once per audience and key. Replay detection is per process (up to 100,000 live entries; a full cache rejects new requests) and is not shared across replicas or restarts, so give each replica its own key or route a caller to one replica when cross-replica replay matters. To rotate, add the new key alongside the old, switch the ingress to it, then remove the old key once its last envelopes have expired (about 90 seconds).

For mutual TLS set `ForwardedIdentity:ClientCertificate:Required`, point `TrustedCertificateAuthoritiesPath` at a mounted PEM bundle and set `AllowedDnsNames` to exact peer DNS SANs. No system roots, wildcard names or CN fallback. `ReloadInterval` defaults to one minute. For delegation, set `OnBehalfOf:Service` if assertions must also match this service.

A rejected forwarded credential leaves the request anonymous; it does not veto an earlier successful native authentication. Signature validity grants no roles, proves no tenant membership and authorizes nothing.

## Claims on a forwarded principal

Arc builds a forwarded principal from the forwarded payload: it copies every payload claim, sets `ClaimTypes.Name` from `userDetails`, sets `ClaimTypes.NameIdentifier` and `sub` from the forwarded identity id (`x-ms-client-principal-id`) after dropping payload copies of those two, and adds one `ClaimTypes.Role` claim per `userRoles` entry.

The provider the ingress signed the caller in with goes to the reserved claim `MicrosoftIdentityPlatformClaims.IdentityProvider` (`Cratis.Arc.Identity`, value `urn:cratis:arc:identity:provider`):

- Arc removes forwarded claims of that type (ignoring case) before adding its own, so there is one value from one source. That is not authenticity: whoever can reach the backend with an unsigned header can choose the value.
- The value is the forwarded `identityProvider` field, copied unchanged and untrimmed. The claim is absent when that field is missing or blank; handle absence explicitly (refuse, or record it as unknown) and never substitute a default provider.
- Read it with `FindFirst` or `FindAll`, which compare claim types the same way the removal does:

```csharp
var provider = principal.FindFirst(MicrosoftIdentityPlatformClaims.IdentityProvider)?.Value;
```

- Never enumerate claims and normalize types, for example with `Trim`. That widens the match to forged types Arc did not remove (such as one with trailing whitespace), and because payload claims come before Arc's claim, `FirstOrDefault` returns the forgery.
- The meaning belongs to the ingress, not to Arc. Cratis AuthProxy forwards its canonical provider key when canonical identity is configured, and then also publishes it as `urn:cratis:identity:provider-key`. Otherwise it forwards the authenticated identity's authentication type, which can be a protocol artifact such as `AuthenticationTypes.Federation` rather than a provider name; for bearer routes this is the route's configured value (`bearer` by default); and `unknown` when it has none. Other ingresses may forward a scheme or display name that changes when the provider is renamed. A present value is therefore not proof of a known provider. Use the claim for audit and diagnostics only. For a durable key, read the claim the ingress publishes for that purpose, or map to an application-owned provider key, and pair it with `NameIdentifier`, never with names or email.

## Identity details

Implement `IProvideIdentityDetails<TDetails>` when the frontend needs more than the principal carries. Arc discovers it; Arc's own default provider does not count.

```csharp
using Cratis.Arc.Identity;

public record StaffDetails(string DisplayName, string? Depot, string Department);

public class StaffDetailsProvider(IStaffDirectory directory) : IProvideIdentityDetails<StaffDetails>
{
    public async Task<IdentityDetails> Provide(IdentityProviderContext context)
    {
        var member = await directory.Find(context.Id);
        var department = context.Claims.FirstOrDefault(claim => claim.Key == "department").Value ?? string.Empty;
        return new IdentityDetails(member is not null, new StaffDetails(context.Name.Value, member?.Depot, department));
    }
}
```

- `IdentityProviderContext` carries `Id` (the `sub` claim, `unknown` when absent), `Name` and `Claims`.
- `Claims` is an `IEnumerable<KeyValuePair<string, string>>`: the key is the claim type and the value the claim value. Read `.Key` and `.Value`; these are not `System.Security.Claims.Claim` objects, so there is no `.Type`. `KeyValuePair` is a struct: `FirstOrDefault(...)` never returns null, so write `.Value`, not `?.Value`, and treat a null `Value` as "claim absent".
- The type argument declares the shape of the details. When discovery exposes `/.cratis/identity-details/schema`, that endpoint describes the shape. Import the generated TypeScript type instead of declaring a frontend copy. The non-generic `IProvideIdentityDetails` has the same `Provide` method but gives the frontend no generated type.
- `IdentityDetails(IsUserAuthorized, Details) { Roles = [...] }`: `Roles` is an optional `init` list of roles the provider grants the user besides the principal's. `/.cratis/me` reports the union (each once, ordinal order, blanks dropped), and `IIdentityProvider.Get<TDetails>()` returns the same union. They are presentation data: Arc does not add them to the principal, so `[Roles]` and policies never see them. Roles the application owns are declared separately (`cratis-arc-authorize-request`).
- `IdentityDetails(IsUserAuthorized, Details)`: `false` makes `/.cratis/me` answer 403. It adds no claims and protects no command or query. What it gates depends on what is in front of the host:
  - **Arc alone:** application entry in the frontend only.
  - **Behind Cratis AuthProxy:** the proxy asks `/.cratis/me` too, and with its default verification the answer is also the proxy's admission verdict. Only a positive answer admits. A `false` is a refusal: by default the person gets the proxy's forbidden page (403) instead of the application; an OIDC provider configured in the proxy to answer a denial as a failed sign-in ends the session and sends the person back to sign-in instead. A failure is not a refusal: when the proxy needs a fresh answer and the provider throws, the host answers with another error or the answer comes too late, the proxy answers 503 Service Unavailable and keeps the person's session, so they are let back in when the host recovers. People whose earlier positive answer the proxy still holds keep getting in meanwhile. Return `true` for everyone who may enter, including people who still need onboarding (say that in `Details`), and keep the provider fast and dependable: while it fails, nobody who needs a fresh answer gets in, which includes everyone signing in. The proxy settings that change this are in `cratis-authproxy-configure`.
- Roles come from the principal the host authenticated. The details provider cannot add a role: nothing it returns satisfies `[Roles]` or a policy.
- Arc picks the provider whenever a DI scope first resolves it, not when the host builds. Arc's endpoint mapping does not resolve it. When discovery finds more than one implementation (a referenced project or package can contribute one), the host still starts, but every resolution throws `MultipleIdentityDetailsProvidersFound`, including your own startup code that resolves it from a scope. In requests that means a signed-in `/.cratis/me`, `IIdentityProvider.Get()` for a signed-in caller, and a `/.cratis/identity-details/schema` request that passes discovery access (anonymous callers included only where anonymous discovery is allowed, by default in Development). Anonymous `/.cratis/me` still answers 401 and `Get()` outside a request returns anonymous, so the conflict can go unnoticed until someone signs in or requests the schema. Pin one with `options.IdentityDetailsProvider = typeof(StaffDetailsProvider)` in `AddCratisArc`, or call `builder.Services.AddIdentityProvider<StaffDetailsProvider>()` after `AddCratisArc`; use the latter in a trimmed or NativeAOT host.
- `/.cratis/me` returns 401 without an authenticated principal. Arc's handlers for `/.cratis/me` (including the 401 and 403 it returns), `/.cratis/users` and `/.cratis/tenants` set `Cache-Control: no-store, private` and add `Cookie` to `Vary`; an existing `Vary: *` is kept. When a response is produced before the handler runs, such as a roster request that authorization refuses, the handler does not add these headers. `/.cratis/me` is specific to the caller; the rosters may be the same for every caller but list development users and tenants. A shared cache such as a CDN or gateway must bypass these routes or honour those headers. One that overrides them risks serving one user's identity to another, or a stale 401 to someone who has just signed in.
- Without a custom provider, authenticated callers pass with empty details.

## Development users and tenants

`ICanProvideUsers` and `ICanProvideTenants` feed `/.cratis/users` and `/.cratis/tenants`, which development tooling uses to switch user and tenant. They are rosters only: they authenticate nobody and prove no membership.

```csharp
using Cratis.Arc.Identity;
using Cratis.Arc.Tenancy;

public class DevelopmentUsers : ICanProvideUsers
{
    public Task<IEnumerable<User>> Provide() => Task.FromResult<IEnumerable<User>>(
    [
        new User(
            new ClientPrincipal
            {
                UserId = "dana@example.test",
                UserDetails = "Dana Dispatcher",
                IdentityProvider = "aad",
                UserRoles = ["dispatcher"]
            },
            Details: new { Depot = "North" })
    ]);
}

public class DevelopmentTenants : ICanProvideTenants
{
    public Task<IEnumerable<Tenant>> Provide() => Task.FromResult<IEnumerable<Tenant>>(
    [
        new Tenant("north", "North depot")
    ]);
}
```

Both endpoints are anonymous in Development and need authentication elsewhere; `Introspection:IdentityDiscovery = false` removes them. Keep development providers out of deployed hosts.

## Simulate a user locally

To try the application as a given user before sign-in exists, send the forwarded identity headers yourself. Do this only in Development, on a host bound to loopback.

1. Register the header scheme and turn the trust on for Development only:
   - A host built with `AddCratis()` already has the header scheme as its default.
   - When the deployed host uses another scheme, make the two registrations mutually exclusive, so the header scheme is the only one in Development:

     ```csharp
     if (builder.Environment.IsDevelopment())
     {
         builder.Services.AddMicrosoftIdentityPlatformIdentityAuthentication();
     }
     else
     {
         builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
             .AddJwtBearer(options => { /* as in the ASP.NET Core host section */ });
     }
     ```

     Registering the header scheme next to the other one is not enough. Each registration sets the default scheme and the last one wins, and an explicit `DefaultAuthenticateScheme` wins over both; the test request is then authenticated by the other scheme and stays anonymous.
   - Set `Cratis:Arc:TrustForwardedIdentityHeaders` to `true` in `appsettings.Development.json`. Do not set it in the `AddCratisArc` callback as the ASP.NET Core host example does: the callback runs after configuration is bound and turns the trust on in every environment.
2. Write the test user as JSON. `userRoles` become the role claims:

   ```json
   {
     "identityProvider": "aad",
     "userId": "e7f664ca-4ecc-45be-84cf-74b6240d049a",
     "userDetails": "dana@example.test",
     "userRoles": ["dispatcher"],
     "claims": [{ "typ": "name", "val": "Dana Dispatcher" }]
   }
   ```

3. Base64-encode it on your own machine, on one line. Never paste an identity into an online encoder.

   ```bash
   python3 -c 'import base64,pathlib; print(base64.b64encode(pathlib.Path("principal.json").read_bytes()).decode())'
   ```

4. Send all three headers; a request that lacks one of them is not authenticated.

   | Header | Value |
   | --- | --- |
   | `x-ms-client-principal` | The Base64 text. |
   | `x-ms-client-principal-id` | The user id. |
   | `x-ms-client-principal-name` | The user name. |

In a browser, set the headers with a header extension. Add a URL filter for the local address (for example `^http://localhost:5173/.*$`) before enabling the profile, never "all requests", and disable the profile afterwards. Use one profile per test user.

Check three cases: no headers (a protected operation refuses the caller as unauthenticated), a user without the required role (refused as unauthorized) and a user with it (the operation runs).

Base64 is not a signature: whoever can send these headers chooses who they are. This loopback-only Development host is the one case where the trust is on without an ingress in front. Never turn the trust on for a host other machines can reach; a `localhost` URL in the browser does not prove the host is bound to loopback only. This checks authorization, not the sign-in the deployed host will use.

## Read the caller in code

Inject `ICurrentPrincipalAccessor` (`Cratis.Arc.Authorization`) and read `Current`, a `ClaimsPrincipal?`. Use it, not identity details, for decisions about the caller.

In an on-behalf session `Current` is the represented user, and `[Authorize]`, `[Roles]` and policies evaluate that user. The actor's roles never grant the represented user access; to restrict by who is acting, check the actor explicitly (see `cratis-arc-authorize-request`). Read the actor with the `Cratis.Arc.Identity` extensions: `principal.GetActor()` returns the acting `ClaimsIdentity`, or null outside such a session; `principal.IsActedOnBehalfOf()` tests for one.

```csharp
if (principals.Current is { } principal && principal.GetActor() is { } actor)
{
    audit.Record(actedBy: actor.Name, onBehalfOf: principal.Identity?.Name);
}
```

`audit` stands for an application service. A request carrying the on-behalf headers (`OnBehalfOfHeaders.ActorHeader`, `OnBehalfOfHeaders.AssertionHeader`) fails authentication unless `OnBehalfOf:Enabled` and `TrustForwardedIdentityHeaders` are both on and the assertion verifies.

Two small helpers exist for edge cases; prefer `Current` and its claims:

- `identity.GetUserIdAsGuid()` (on `IIdentity`, namespace `System.Security.Principal`) parses the `ClaimTypes.NameIdentifier` claim as a `Guid`. It returns `Guid.Empty` when the claim is absent and throws `FormatException` when the value is not a Guid. A forwarded principal has that claim; a JWT principal with `MapInboundClaims = false` has `sub` instead.
- `request.GetClientPrincipal()` (`Cratis.Arc.Identity`, on `HttpRequest`) decodes the `x-ms-client-principal` header into a `ClientPrincipal`, or returns null without the header. It only decodes: it checks neither the trust option nor a signature, and throws on text that is not Base64. Use it in custom middleware only behind the same ingress boundary, never to authenticate.

Inject `IIdentityProvider` (`Cratis.Arc.Identity`) when backend code needs the same identity result the frontend receives.

- `Get()` and `Get<TDetails>()` build it from the current principal and the details provider. With no request context or no authenticated principal the result is anonymous.
- `Get()` ignores the `.cratis-identity` cookie: a client setting that cookie cannot change the identity or roles. `SetCookieForHttpResponse(result)` writes the result as the response body and only expires a legacy cookie; it neither writes a cookie nor establishes a principal.
- `ModifyDetails<TDetails>(transform)` applies only when the details are a `TDetails`. It then writes the modified result as the current response (write no other body after it) and saves nothing; persist a change through an application operation the details provider reads.
- The result is presentation data: do not authorize from its `IsAuthenticated`, `IsAuthorized`, roles or details. Keep secrets and unnecessary personal data out of details, since they reach the browser.

## Avoid

- Do not enable `TrustForwardedIdentityHeaders` without the ingress boundary; anyone who reaches the backend could then name themselves. The only exception is the loopback-bound Development host in "Simulate a user locally".
- Do not accept custom headers such as a user id or role header without the same boundary.
- Do not authorize from `IdentityDetails`, the development rosters or a tenant header.
- Do not read or write the `.cratis-identity` cookie in application code. The Arc frontend reads identity from `/.cratis/me`; on the server use `IIdentityProvider` for presentation data and `ICurrentPrincipalAccessor` for the principal.
- Do not normalize claim types when reading reserved claims, and do not persist the provider claim as a durable key.
- Do not test only the valid token: cover missing, malformed, expired, wrong-issuer and wrong-audience credentials, and forged forwarded headers.
