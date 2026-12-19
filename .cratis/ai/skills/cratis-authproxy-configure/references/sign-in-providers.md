<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/sign-in-providers.md -->
# Sign-in providers

## Contents

- OpenID Connect providers
- OAuth providers such as GitHub
- One provider or several
- Register the callbacks at the provider
- Providers that let anyone register
- Sign in with a one-time code
- Anti-patterns

## OpenID Connect providers

Declare a provider that publishes an OpenID Connect discovery document under `Cratis:AuthProxy:Authentication:OidcProviders`:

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
      }
    }
  }
}
```

| Property | Meaning |
|---|---|
| `Name` | The name shown on the provider-selection page. It also gives the scheme name. |
| `Type` | `Microsoft`, `Google`, `Apple`, `CratisIdentity` or `Custom`. Use `Custom` for any other OpenID Connect provider, such as Keycloak. `CratisIdentity` applies the Cratis Identity profile: authorization code with PKCE and only the `openid profile` scopes plus those configured. |
| `Authority` | The provider's authority URL. |
| `ClientId`, `ClientSecret` | The application registered at the provider. |
| `Scopes` | Scopes in addition to `openid`, `profile` and `email` (`openid` and `profile` for `CratisIdentity`). |

Supply `ClientSecret` from a secret store or an environment variable (`Cratis__AuthProxy__Authentication__OidcProviders__0__ClientSecret`), never from a committed file.

## OAuth providers such as GitHub

GitHub publishes no discovery document. Declare it under `Authentication:OAuthProviders` with its endpoints named:

```json
{
  "Name": "GitHub",
  "Type": "GitHub",
  "AuthorizationEndpoint": "https://github.com/login/oauth/authorize",
  "TokenEndpoint": "https://github.com/login/oauth/access_token",
  "UserInformationEndpoint": "https://api.github.com/user",
  "ClientId": "<client-id>",
  "ClientSecret": "<client-secret>",
  "Scopes": [ "read:user", "user:email" ],
  "ClaimMappings": {
    "sub": "id",
    "name": "name",
    "preferred_username": "login",
    "email": "email"
  }
}
```

- `ClaimMappings` turns the provider's user-information JSON into claims: the key is the claim to create, the value is the JSON field to read.
- Add the `read:org` scope to a GitHub provider when admission depends on organization or team. See [admission.md](admission.md).
- An OAuth provider has no end-session endpoint, so sign-out clears the proxy session only. It also cannot prove when the person signed in, so fresh-authentication rules cannot be satisfied. See [sessions-and-logout.md](sessions-and-logout.md).

## One provider or several

OIDC and OAuth providers count together.

| Configured | An unauthenticated browser navigation |
|---|---|
| One provider | Is redirected straight to that provider. |
| Several providers | Gets the provider-selection page. |

Each provider has a login endpoint at `/.cratis/login/{scheme}`. The scheme is the provider `Name` in lowercase with spaces replaced by hyphens: `My Provider` becomes `my-provider`. Link to that endpoint to start sign-in with one specific provider.

## Register the callbacks at the provider

Register these addresses on the proxy's public host at the provider:

| Address | Purpose |
|---|---|
| `https://<proxy-host>/signin-{scheme}` | The sign-in callback (redirect URI). |
| `https://<proxy-host>/.cratis/logout/callback` | The post-logout redirect URI. Only for an OIDC provider that advertises an end-session endpoint; without one, sign-out ends the proxy session only. |

A proxy that serves several hosts needs the callbacks registered for each host, or one host set aside for the handshake with `SignIn:CallbackHost`.

## Providers that let anyone register

A social provider signs in every account it has. Two settings limit who gets through:

- `RequireVerifiedEmail: true` on an OIDC provider refuses the sign-in unless the person carries exactly one e-mail address and the provider reports it as verified. It defaults to `false`.
- A required claim decides who is admitted after sign-in. See [admission.md](admission.md).

## Sign in with a one-time code

An OIDC provider entry with `Type: Code` signs a person in with an e-mail address and a short code. It needs no `Authority` or `ClientId`.

- The proxy issues and verifies the code. The application decides who may sign in, writes the mail and delivers it.
- Required settings on the provider's `Code` block: `RequestUrl` (the application endpoint the proxy posts a signed request to) and `Attestation` (how that request is signed).
- Use it when the people who sign in are already known to the application and a separate identity service only to send codes is not wanted.

## Anti-patterns

- A login page, password handling or token validation in the application. The proxy owns sign-in.
- Declaring GitHub under `OidcProviders`. It has no discovery document.
- A public social provider with no admission requirement on a public host. Everyone with an account gets in.
- A client secret in a committed configuration file.
