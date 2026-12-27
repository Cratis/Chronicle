<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/authentication.md -->
# Kernel authentication and administrators

## Contents

- Default: the kernel's own authority
- First administrator
- Client applications
- Administrator operations
- Sign-in throttling
- Event store grants
- Alternatives

Authentication is on by default (`authentication.enabled`). Environment names
follow `Cratis__Chronicle__Authentication__<Setting>`.

## Default: the kernel's own authority

The kernel issues tokens itself. Users sign in to the Workbench and CLI with a
password; applications connect with a client id and secret. Nothing needs
configuring beyond the first administrator and the client applications.

## First administrator

| Setting | Default | Meaning |
| --- | --- | --- |
| `authentication.defaultAdminUsername` | `admin` | Name of the administrator created at first start |
| `authentication.initialAdminSetupToken` | unset | Token the Workbench setup page requires. Unset, the kernel writes a generated token to its log |
| `authentication.adminUser.username`, `.password`, `.email`, `.requirePasswordChangeOnFirstLogin` | unset | Preconfigure the administrator and skip interactive setup |

Choose one path: supply `adminUser.password` from a secret for automated
deployments, or complete the setup page with the setup token. Keep the kernel
private until setup is done, treat the token and logs containing it as
credentials, and remove a configured token afterwards. A configured password
never overwrites one that is already set. Use the same values on every node.
A development image instead signs in with its built-in development password.

## Client applications

`clients` is a list of `clientId` / `clientSecret` pairs created at startup
(`Cratis__Chronicle__Clients__0__ClientId`, `__ClientSecret`). Supply secrets
from a secret store. Further applications can be added from the Workbench
**Applications** screen or with the CLI's `applications add` command.
`clients[].eventStores[]` gives a configured client explicit store grants; see
Event store grants.

## Administrator operations

With Chronicle's internal authority, only signed-in users on the administrator
roster are administrators; an application (client-credentials) token never is
and cannot be added to the roster. With an external authority, any validated
token that carries the configured `authentication.externalAdministratorClaim`
is an administrator, whether it is a user or a client-credentials token; these
mapped administrators are not roster members. What needs an administrator:

- An application (non-System) event store: operations such as stopping its
  jobs or recovering its observer partitions need no administrator, are never
  logged as would-deny and are not affected by either enforcement flag.
- The System event store: always requires an administrator.
- Granting and revoking administrator privilege: always requires an
  administrator while authentication is on; audit mode does not apply.
- No event store (user and application management, kernel-scoped job and
  observer operations): `authentication.enforceAdministratorPolicyForOperations`
  defaults to `false`, so a call that would be denied is logged as a warning
  and allowed.
- `authentication.enforceDestructiveOperations` (default `false`), when
  `true`, independently refuses non-administrators destructive kernel-scoped
  operations and compliance key operations that reach beyond the requested
  event store.

System or kernel-scoped work must run as a roster administrator or as an
external caller matched by `authentication.externalAdministratorClaim`; never
try to add an application to the administrator roster. Review the would-deny
warnings, confirm the operators are administrators, then set
`enforceAdministratorPolicyForOperations` to `true` on every node; enforcement
is not cluster-wide until every node has it. The last active
administrator cannot be removed. If no administrator remains, set
`authentication.administratorRecovery.username` (an existing active user) and
a fresh `.nonce` on every node, restart, confirm the grant, and remove the
setting.

## Sign-in throttling

Under `authentication.signInThrottling`: `maxFailedAttempts` 5 per user name
and address (`0` disables), `maxFailedAttemptsPerUsername` 50 across addresses,
`windowSeconds` 300, `lockoutSeconds` 300, `maxTrackedEntries` 10000. New
passwords need at least eight characters.

## Event store grants

A grant names which ordinary event stores a caller may use. Grants never
confer administrator privilege and never cover the System store.

| Setting | Meaning |
| --- | --- |
| `authentication.enforceStoreEntitlements` | `false` (default) only audits store-access decisions; `true` requires an explicit grant for store-scoped capabilities, including compliance operations |
| `clients[].eventStores[]` | Grants for a configured client application |
| `authentication.eventStoreAccess[]` | Grants for principals of an external authority |

Each grant entry takes:

| Field | Requirement |
| --- | --- |
| `eventStore` or `allEventStores` | Exactly one: a store name, or `allEventStores: true` for every ordinary store |
| `namespace` | Omit for every namespace, or name one |
| `access` | A non-empty combination of `Read`, `Append` and `Manage`, such as `"Read, Append"` |
| `issuer`, `subject` (external only) | Both required and matched exactly; a grant for a whole issuer is not possible |
| `isClient` (external only) | `true` when `subject` is a client identifier rather than a token subject |

An invalid entry fails startup. Rehearse with enforcement off, read the audit
of decisions, then turn `enforceStoreEntitlements` on.

## Alternatives

- **External authority.** Set `authentication.authority` (HTTPS),
  `authentication.audience` (default `chronicle`) and keep
  `requireHttpsMetadata` `true`. Use when an identity provider must issue all
  tokens, and always when the kernel runs without its own TLS behind a proxy.
  Callers bring their own bearer token. By default no external principal is
  an administrator, so administrator-only and System-store operations are
  denied to them. To grant administrator privilege, set
  `authentication.externalAdministratorClaim.type` and `.value`: a caller whose
  validated token carries that exact claim (case-sensitive, whole value; any
  element of an array claim) is an administrator for that request. Nested
  claims and space-delimited scope strings do not match, so have the identity
  provider emit a flat claim. A mapping without `authority`, or a malformed
  one, fails startup. Give external principals ordinary store access with
  `authentication.eventStoreAccess[]`; see Event store grants.
  Federation client ids in `federation.enrollment.applications` and
  `federation.hosted.applications` get their capability only when the token
  also carries `authentication.externalApplicationClaim` (`type`, `value`,
  for example `idtyp` and `app`), a claim the provider puts only on tokens it
  issues to an application; unset, those lists grant nothing.
- **Workbench sign-in through a reverse proxy.** Set
  `authentication.http.mode` to `TrustedProxy` (default `Chronicle`) when a
  proxy such as an OAuth forward-auth gateway already signs users in. The
  kernel then takes the Workbench user from the proxy's headers
  (`authentication.http.trustedProxy.userHeader`, `emailHeader`, `nameHeader`,
  `groupsHeader`; the defaults suit common forward-auth proxies) and disables
  every password sign-in, so no administrator password or setup token is
  needed. Applications are unaffected and still present client id and secret.
  - Tell the kernel how to recognise the proxy, or startup fails:
    `trustedProxy.sharedSecret` (sent in `sharedSecretHeader`), address trust
    (`knownProxies`, `knownNetworks`, `trustLoopback`), or both, in which case
    both must hold. Prefer the shared secret where addresses change. This
    list is separate from `forwardedHeaders`.
  - Set `trustedProxy.administratorGroup`. Without it **every** proxied user
    is an administrator. The administrator roster does not apply to proxy
    users.
  - The proxy must strip these headers from incoming requests before adding
    its own. Set `trustedProxy.signOutUrl` to give the Workbench a logout.
- **Authentication off.** `authentication.enabled: false` removes sign-in,
  users and the token endpoint; every endpoint answers anonymously and clients
  connect with `auth=none` in the connection string. Use only for a kernel
  embedded in one process or container, reachable over loopback and thrown away
  with it. On any reachable network it publishes the whole event store.
