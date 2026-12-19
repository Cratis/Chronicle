<!-- cratis-ai-managed: skills/cratis-screenplay-authentication-and-onboarding/references/environment-keys.md -->
# Environment keys for authentication and onboarding

## Contents

- Listing and checking keys
- Provider settings
- Optional provider settings
- Startup failures

## Listing and checking keys

`screenplay environment` lists the keys a model derives:

```bash
screenplay environment ./model                 # one key per line, secrets marked "(secret)"
screenplay environment ./model --format json   # keys[]: key, secret, source, owner, description
```

- Pass the model root the application uses: a folder, or the root `.play` file when imports select
  the model. The default path is the current directory.
- JSON `source` is `AuthenticationProvider` or `Onboarding` for these keys. For a provider key,
  `owner` is the provider identity; for a mail key, it is `onboarding`.
- The command exits `0` when it lists keys, `1` when the model has errors, and `2` for bad
  arguments, an unavailable path or a folder with no `.play` files. A model that needs nothing
  prints one line saying so.

With a Cratis CLI environment selected:

- `cratis config --requires ./model` lists every key with its kind (`setting` or `secret`) and
  whether it is `set` or `missing`. It never prints a value. It exits `5` while a key is missing or
  an extension is not restored.
- `cratis config --missing <path>` lists only the missing keys and exits `5` when any key is
  missing. `<path>` is a model or a saved key list. A key list is a JSON array of names, or one bare
  key per line with blank lines and `#` comments ignored. Do not include the display-only `(secret)`
  marker. A model that does not compile also exits `5`.

## Provider settings

A `provider` line derives only the keys the provider cannot work without. AuthProxy reads more,
optional settings under the same prefix, `authentication.providers.<Identity>.<setting>`. Neither
command above lists them. Add an optional setting to an environment only when that provider needs
it. `cratis run` passes every key under a provider's prefix to AuthProxy.

| Kind | Required keys | Optional keys |
|---|---|---|
| `EntraId` | `tenantId`, `clientId`, `clientSecret` | `authority`, `scopes`, `responseMode`, `invitationCompletion` |
| `Google` | `clientId`, `clientSecret` | `authority`, `scopes`, `responseMode`, `invitationCompletion` |
| `Apple` | `clientId`, `clientSecret` | `authority`, `scopes`, `responseMode`, `invitationCompletion` |
| `OpenId` | `authority`, `clientId`, `clientSecret` | `scopes`, `responseMode`, `invitationCompletion` |
| `GitHub` | `clientId`, `clientSecret` | `authorizationEndpoint`, `tokenEndpoint`, `userInformationEndpoint`, `verifiedEmailEndpoint`, `issuer`, `scopes`, `invitationCompletion` |

`clientSecret` is always a secret. For `Apple` it is the signed client-secret token that Apple
requires. `tenantId` is the Entra directory id or domain.

## Optional provider settings

- `authority`: the issuer address people sign in at. Set it only to replace the default:
  `https://login.microsoftonline.com/<tenantId>/v2.0` for `EntraId`, `https://accounts.google.com`
  for `Google` and `https://appleid.apple.com` for `Apple`. `OpenId` has no default, so it is required.
- `scopes`: the scopes to request, separated by commas or spaces. It replaces the provider's
  default list; for `GitHub` that list is `read:user user:email`.
- `responseMode`: how an OIDC provider returns the authorization code, `Query` (the default) or
  `FormPost`. Any other value stops AuthProxy at startup. `Apple` needs `FormPost` when it is asked
  for the person's name or email.
- `invitationCompletion`: whether this provider may complete an onboarding invitation with a signed
  identity. It is on for every provider when the application has onboarding. Set it to `false` to
  exclude one provider; ordinary sign-in still works. Without onboarding, it stays off. The
  identity's lowercase form is the provider key, and the subject is `oid` for `EntraId` and `sub`
  for the other kinds.
- `authorizationEndpoint`, `tokenEndpoint`, `userInformationEndpoint`, `verifiedEmailEndpoint` and
  `issuer` (`GitHub` only): GitHub publishes no discovery document, so its endpoints are named. All of
  them default to github.com; override them only for a GitHub host at another address.

## Startup failures

- A missing required key stops AuthProxy before it listens. It prints one line that names the
  environment and the key, never the value, and exits with code `78`.
- Two provider identities that differ only by case stop AuthProxy at startup. The compiler accepts
  them, so keep identities unique ignoring case.
- Certificate or federated client credentials are not settings: configure such a provider in
  AuthProxy directly instead of through these keys.
