---
name: cratis-authproxy-configure
description: "Use when putting Cratis AuthProxy in front of an application or changing its configuration: sign-in providers, who is admitted (required claims, GitHub organization or team membership), tenant resolution and switching (including the endpoint that lists a person's tenants), machine clients that get tokens from the proxy (client credentials, `/.cratis/token`), sessions and sign-out, how soon removed access takes effect, telling the backend when a person signs in or returns (sign-in callback, last active), routing to services, running it in production or under Aspire. Not for authorizing a command or query (`cratis-arc-authorize-request`) or reading identity in the backend (`cratis-arc-host-application`)."
---
<!-- cratis-ai-managed: skills/cratis-authproxy-configure/SKILL.md -->

# Configure Cratis AuthProxy: the ingress that signs people in

## Contents

- What AuthProxy owns
- Default path
- What the backend must do
- What a caller gets
- Decide by situation
- Reference index
- Anti-patterns
- Verify

## What AuthProxy owns

Cratis AuthProxy is the default ingress for a Cratis application. It runs as its own container in front of the frontend and the backend. Nothing in the application references it.

| AuthProxy owns | The application owns |
|---|---|
| Sign-in at the identity provider, the session cookie, sign-out | No login page, no password or token handling |
| Who is admitted at all | Authorization of each command and query (`cratis-arc-authorize-request`) |
| Which tenant a request belongs to | What the tenant may see and do (`cratis-arc-isolate-tenant`) |
| Routing to the frontend and the backend | The answer on `/.cratis/me` for the signed-in person |

All configuration lives under `Cratis:AuthProxy`, in `appsettings.json` or as environment variables with `__` between segments (`Cratis__AuthProxy__Session__Lifetime`). Under Aspire the same settings are written by AppHost methods: see [references/aspire.md](references/aspire.md).

## Default path

One application, one sign-in provider, one tenant. Run the `cratis/authproxy` image with:

```json
{
  "Cratis": {
    "AuthProxy": {
      "Authentication": {
        "OidcProviders": [
          {
            "Name": "Microsoft",
            "Type": "Microsoft",
            "Authority": "https://login.microsoftonline.com/<tenant-id>/v2.0",
            "ClientId": "<client-id>",
            "ClientSecret": "<client-secret>"
          }
        ]
      },
      "TenantResolutions": [
        { "Strategy": "Specified", "Options": { "TenantId": "acme" } }
      ],
      "Services": {
        "main": {
          "Backend": { "BaseUrl": "http://backend:8080/" },
          "Frontend": { "BaseUrl": "http://frontend:3000/" }
        }
      }
    }
  }
}
```

1. **Provider.** One entry signs people in. Register `https://<proxy-host>/signin-microsoft` as the redirect URI and `https://<proxy-host>/.cratis/logout/callback` as the post-logout redirect URI at the provider. Supply `ClientSecret` from a secret store.
2. **Tenant.** At least one tenant resolution is required: the proxy refuses to start without one while a service uses the default identity verification. `Specified` fixes one tenant for the deployment.
3. **Service.** `/api/...` goes to the backend, everything else to the frontend.
4. **Admission.** Add a required claim when the provider signs in more people than should get in. See [references/admission.md](references/admission.md).

## What the backend must do

1. **Trust the forwarded identity.** Arc ignores identity headers until it is told to trust them. Enable that, and sign the hop so the backend can tell the proxy from any other caller. `cratis-arc-host-application` (identity reference) teaches the backend settings; under Aspire one AppHost call sets both sides.
2. **Answer `/.cratis/me`.** After sign-in the proxy calls `GET /.cratis/me` on the backend. With the default `Required` verification only a positive answer admits the person; a refusal, an error or no answer in time keeps everyone out. Arc serves the endpoint. An identity details provider that returns `IsUserAuthorized: false` refuses the person.
3. **Be reachable only through the proxy.** The proxy removes identity and tenant headers a caller sent and writes its own. A route around the proxy does neither.
4. **Keep the default tenant header.** The proxy writes the tenant to `x-cratis-tenant-id`, which Arc reads by default.

## What a caller gets

| Caller | Response |
|---|---|
| A browser navigating to a page, not signed in | Redirect to the provider, or the provider-selection page when several are configured |
| A `fetch`, command, query or API client without a session | `401`. Never a login page. |
| A signed-in person who is not admitted | `403` by default. When the application refuses a person who signed in through an OIDC provider set to `DenialResponse: FailedSignIn`, the session ends instead: a navigation is redirected to sign-in with a failed-sign-in notice, anything else gets `401`. |
| A signed-in person when a `Required` service cannot be asked | `503`. The session is kept; it is an outage, not a refusal. |
| A signed-in, admitted person | The request is forwarded with identity and tenant headers |

## Decide by situation

| Situation | Do | Read |
|---|---|---|
| Add Microsoft, Google, GitHub or another provider | Declare it under `Authentication` | [sign-in-providers.md](references/sign-in-providers.md) |
| Only some people at the provider may enter | Require a claim | [admission.md](references/admission.md) |
| Only members of a GitHub organization or team may enter | `read:org` scope and a required `urn:github:` claim | [admission.md](references/admission.md) |
| The application decides who may enter | Answer `/.cratis/me`; keep `Required` | [admission.md](references/admission.md) |
| Roles are assigned outside the identity provider (Cratis Identity access control) | `RoleAuthorities` on the service | [role-authorities.md](references/role-authorities.md) |
| Several tenants | Choose a resolution strategy | [tenant-resolution.md](references/tenant-resolution.md) |
| A signed-in person with no organization yet | `Tenantless: true` on a service with its own `Hosts` or `PathPrefix` | [tenant-resolution.md](references/tenant-resolution.md) |
| A person switches between tenants | `Selection` strategy and `/.cratis/select-tenant` | [tenant-resolution.md](references/tenant-resolution.md) |
| The application serves the list of a person's tenants | `GET` endpoint, signed in the `Selection` options, `5xx` on failure | [tenant-resolution.md](references/tenant-resolution.md) |
| Add a sign-out link | Navigate to `/.cratis/logout` | [sessions-and-logout.md](references/sessions-and-logout.md) |
| The backend must know when a person signs in or comes back (last active, first-use work) | `SignInCallback` on the service | [sessions-and-logout.md](references/sessions-and-logout.md) |
| A sensitive page needs a recent sign-in | `FreshAuthentication` on the path | [sessions-and-logout.md](references/sessions-and-logout.md) |
| Several applications behind one sign-in | Route by host, path prefix or header | [services-and-routing.md](references/services-and-routing.md) |
| A webhook or public page without sign-in | `AnonymousPaths` on the service | `cratis-arc-authorize-request` |
| A CLI, agent or other program calls the API with a token from an authorization server | A bearer route | `cratis-arc-authorize-request` |
| A program calls the API with a client id and secret the application owns | `ClientCredentials` on the service; the client posts to `/.cratis/token` | [services-and-routing.md](references/services-and-routing.md) |
| The backend calls another API as the user | `AccessToken` on the service | [services-and-routing.md](references/services-and-routing.md) |
| A background job acts as the person at the identity provider (for example GitHub), with no browser request | `KeepTokens` on the provider, `ProviderTokenGrants:Clients`; the service posts to `/.cratis/provider-tokens` | [services-and-routing.md](references/services-and-routing.md) |
| A live query drops after minutes of silence | Raise `ActivityTimeout` | [services-and-routing.md](references/services-and-routing.md) |
| More than one replica, or people are signed out at restart | Share the data protection key ring | [operations.md](references/operations.md) |
| TLS ends at an ingress in front of the proxy | Declare trusted proxies | [operations.md](references/operations.md) |
| Health probes | Enable the management listener | [operations.md](references/operations.md) |
| The AppHost is Aspire | Use the AppHost methods | [aspire.md](references/aspire.md) |

## Reference index

| Reference | Read when |
|---|---|
| [references/sign-in-providers.md](references/sign-in-providers.md) | Adding or changing a sign-in provider, registering callbacks, or offering sign-in by e-mail code. |
| [references/admission.md](references/admission.md) | Deciding who gets past the proxy: required claims, admitting only a GitHub organization or team, the `/.cratis/me` verdict, what a refused person sees. |
| [references/tenant-resolution.md](references/tenant-resolution.md) | Choosing how the tenant is resolved, verifying it exists, serving or securing the endpoint that lists a person's tenants, handling its outages and removed tenant access, or building a tenant switcher. |
| [references/sessions-and-logout.md](references/sessions-and-logout.md) | Setting session lifetime, adding sign-out, requiring a recent sign-in, receiving the sign-in callback (payload, headers, delivery guarantees), or handling a `401` in the frontend. |
| [references/services-and-routing.md](references/services-and-routing.md) | Routing several services, limiting forwarded paths, reading the forwarded headers, or keeping long-lived connections open. Also any machine client: client credentials, `/.cratis/token`, the verification endpoint, refresh tokens, provider token grants for background work. |
| [references/role-authorities.md](references/role-authorities.md) | Taking a service's roles from an endpoint such as Cratis Identity: `RoleAuthorities`, `BestEffort` or `Required`, bearer routes, `TrustServiceRoles`, `WithRoleAuthority`. |
| [references/operations.md](references/operations.md) | Deploying: key ring, ingress, health probes, TLS to the backend, custom pages, telemetry. |
| [references/aspire.md](references/aspire.md) | Wiring the proxy in an Aspire AppHost. |

## Anti-patterns

- Building sign-in, session handling or token validation in the application.
- A backend that trusts forwarded identity while it is reachable around the proxy.
- A public host with a social provider and no admission requirement.
- Treating admission at the proxy as authorization of commands and queries.
- Sending `x-cratis-tenant-id` from the frontend to choose a tenant.
- Changing a service to `BestEffort` verification because `/.cratis/me` fails.
- Deploying several replicas without a shared key ring.

## Verify

1. Open the application in a private browser window: the provider's sign-in appears.
2. After sign-in the application loads and shows the signed-in person.
3. Call an API path without the session cookie: the answer is `401`, not a page.
4. Sign in with an account that should not be admitted: the answer is `403`.
5. Navigate to `/.cratis/logout`, then call an API path: the answer is `401`.
