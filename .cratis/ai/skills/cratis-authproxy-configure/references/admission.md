<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/admission.md -->
# Admission: who gets past the proxy

## Contents

- Which gate decides
- Require a claim
- GitHub organizations and teams
- Narrow one service
- Let the application decide
- What a refused caller sees
- What the claim gate never covers
- Hide the deployment entirely
- Anti-patterns

## Which gate decides

Signing in proves who a person is. It does not decide whether they may come in. A social provider signs in every account it has, so on a public host declare who is admitted.

| The decision depends on | Use |
|---|---|
| A claim the sign-in provider issues: a role, a group, a GitHub organization or team | [Required claims](#require-a-claim) in the proxy. The default. |
| Application data: an invitation, a subscription, a membership the application stores | The application's [identity details](#let-the-application-decide). |
| Both | Both. Each one can refuse on its own. |

These gates decide who reaches the application at all. Each command and query still declares its own authorization: see `cratis-arc-authorize-request`.

## Require a claim

```json
{
  "Cratis": {
    "AuthProxy": {
      "Authorization": {
        "RequiredClaims": [
          { "Claim": "urn:github:organization", "AnyOf": [ "Acme" ] }
        ]
      }
    }
  }
}
```

- Several entries in `RequiredClaims` must all be satisfied.
- Several values in one `AnyOf` are alternatives; one match is enough.
- Without `AnyOf` the claim only has to be present. Use that when the provider issues the claim solely to the people who should get in.
- Values are compared case-insensitively.
- An entry with a blank `Claim` stops the proxy at startup.
- The gate is off until a requirement is declared.

## GitHub organizations and teams

Add the `read:org` scope to the GitHub provider (`write:org` or `admin:org` also work; `read:org` is the least). The proxy then reads the person's organizations and teams during sign-in and adds them as claims:

| Claim | Value | Example |
|---|---|---|
| `urn:github:organization` | The organization's GitHub login | `Acme` |
| `urn:github:team` | `organization/team-slug` | `Acme/operations` |

Without the scope the claims are absent and every requirement on them refuses.

Admit members of one organization who are on a given team with the scope on the provider and two requirements:

```json
{
  "Cratis": {
    "AuthProxy": {
      "Authentication": {
        "OAuthProviders": [
          {
            "Name": "GitHub",
            "Type": "GitHub",
            "AuthorizationEndpoint": "https://github.com/login/oauth/authorize",
            "TokenEndpoint": "https://github.com/login/oauth/access_token",
            "UserInformationEndpoint": "https://api.github.com/user",
            "ClientId": "<client-id>",
            "Scopes": [ "read:user", "user:email", "read:org" ],
            "ClaimMappings": { "sub": "id", "name": "name", "preferred_username": "login", "email": "email" }
          }
        ]
      },
      "Authorization": {
        "RequiredClaims": [
          { "Claim": "urn:github:organization", "AnyOf": [ "Acme" ] },
          { "Claim": "urn:github:team", "AnyOf": [ "Acme/operations" ] }
        ]
      }
    }
  }
}
```

Supply `ClientSecret` from a secret store. See [sign-in-providers.md](sign-in-providers.md) for the provider itself.

- **Team value.** Write `organization/team-slug`. The slug is the last segment of the team's URL, not its display name.
- **The organization entry is optional next to a team entry.** A team value already names its organization, so only a member of that organization's team can match it. Keep the organization entry as the default: it states the intent and still holds if the team entry is later removed. A team entry alone admits the same people.
- **Several teams.** List them in one `AnyOf` to admit a member of any of them. Separate entries in `RequiredClaims` must all be satisfied.
- **`Type` must be `GitHub`.** It is what makes the proxy read memberships. `ClaimMappings` cannot produce them: GitHub's user endpoint returns nothing about membership.
- **Read at sign-in, not per request.** The claims live in the session. A person removed from the team keeps access until the session ends, at most `Session:Lifetime` (12 hours by default) while `Session:SlidingExpiration` is off, which is the default. With it on, activity extends the session, so an active person keeps the old memberships. Keep it off and shorten `Lifetime` when removal must take effect sooner.
- **A failed read refuses.** When GitHub cannot be reached during sign-in the claims are absent, and the requirement refuses the person. Signing in again reads them again.
- **Organization approval.** GitHub lists only organizations that let the OAuth app see them. An organization that restricts third-party applications must approve the app, or its members are refused.
- **Limits.** The proxy reads up to 500 organizations and 500 teams per person.
- **GitHub Enterprise Server.** Point the three endpoints at the server; the membership endpoints follow `UserInformationEndpoint`.
- **In the backend.** The claims are part of the forwarded principal, so the application can read them without calling GitHub.

## Narrow one service

The same block on a service applies in addition to the root requirements:

```json
"Services": {
  "admin": {
    "Frontend": { "BaseUrl": "http://admin-web:3000/" },
    "Authorization": {
      "RequiredClaims": [
        { "Claim": "urn:github:team", "AnyOf": [ "Acme/operations" ] }
      ]
    }
  }
}
```

A service can narrow who reaches it, never widen it. The root requirements are a floor for every request that arrives on a proxy session. A bearer route is the one exception: with `IgnoreDeploymentRequiredClaims` it is held to its own `RequiredClaims` only, in place of the root and service requirements.

## Let the application decide

After sign-in the proxy calls `GET /.cratis/me` on each service that has a `Backend`, unless it sets `Tenantless: true` or `ResolveIdentityDetails: false`. With the default `IdentityVerification: Required` the answer is the admission verdict for that person in that tenant:

- Only a positive answer admits.
- A refusal, an error or no answer within the timeout (10 seconds by default) keeps the person out.

In an Arc backend the answer comes from the identity details provider: `IsUserAuthorized: false` refuses. See `cratis-arc-host-application` (identity reference) for writing it.

| Setting on the service | Use when |
|---|---|
| `IdentityVerification: Required` (default) | The application decides who may enter. Fails closed. |
| `IdentityVerification: BestEffort` | The endpoint only adds display details. A `403` denies, and so does a call the proxy cannot sign when the service is set up for the signed hop. An unavailable service does not keep anyone out. |
| `ResolveIdentityDetails: false` | The service has no `/.cratis/me` at all. |

- A positive verdict is reused: `Session:IdentityRevalidationInterval` (10 minutes by default) bounds the verdict stored with the session, and `Session:IdentityResultCacheDuration` (30 seconds by default) bounds the proxy's in-memory copy. Removing a person's access does not take effect on the next request, and neither setting is an exact deadline. Lower both to shorten the delay.
- When a `Required` service cannot be asked, the person gets `503` and keeps the session. That is an outage, not a refusal.
- `Required` needs a tenant: the proxy refuses to start with a `Required` service and no entry in `TenantResolutions`. See [tenant-resolution.md](tenant-resolution.md).
- A `roles` field in the answer is ignored unless the service sets `TrustServiceRoles: true`, and then it reaches only that service. Roles otherwise come from the sign-in provider's claims and the service's role authorities: see [role-authorities.md](role-authorities.md).

## What a refused caller sees

| Caller | Response |
|---|---|
| A signed-in person who lacks a required claim | The not-authorized page with `403` and a sign-out link. |
| A bearer-route caller that lacks a required claim | `403` with the JSON body `{"error":"forbidden"}`. |
| A caller with no session | Not this gate: sign-in for a browser navigation, `401` for anything else. |

A caller refused by a required claim reaches nothing: no request is forwarded and `/.cratis/me` is not called. The proxy logs each refusal at warning level with the claim type that was not satisfied; look there first when someone is refused unexpectedly.

## What the claim gate never covers

- **Paths in a service's `AnonymousPaths`.** They are public by declaration. Declare the narrowest prefix that works and let the application authorize what it serves there.
- **The proxy's own sign-in and sign-out endpoints.** A person must reach them to obtain the claims.

## Hide the deployment entirely

By default the sign-in surface answers anyone, because a person has to reach it to sign in. For a deployment whose existence must not be discoverable, set `Admission:Mode` to `CapabilityOnly` and `Admission:Capability:VerifierUrl` to a verifier the deployment owns. The proxy then answers `404` to application paths, pages and the sign-in surface until a caller presents a capability the verifier admits. The management listener's health paths are not behind this gate. Admission decides whether anything is reachable; sign-in, required claims and tenancy apply unchanged afterwards. Use it only for that requirement.

## Anti-patterns

- A public host with a social provider and neither a required claim nor a `Required` identity verdict. Every account at that provider gets in.
- Treating the proxy gate as the application's authorization. It is the first gate; operations still declare `[Authorize]` or roles.
- Returning roles from `/.cratis/me` and expecting them on the forwarded principal without `TrustServiceRoles`.
- Switching a service to `BestEffort` to get past a failing `/.cratis/me`. It admits exactly when the proxy knows least. Fix the endpoint.
- A broad prefix such as `/api` in `AnonymousPaths`. It opens every operation under it.
