---
title: Authentication in Cratis Chronicle Server
description: Configure Chronicle Server authentication, using its built-in OpenIdDict authority or an external OAuth provider, behind a proxy or turned off.
---
Authentication is enabled by default. When `authority` is not configured, Chronicle uses its built-in OpenIdDict OAuth authority. When `authority` is set to an external OAuth provider URL, Chronicle will use that instead of the internal authority.

The legacy `identityProvider.certificate` option is ignored; see [Identity Provider Certificate](identity-provider-certificate.md) for migration.

## Example configuration

```json
{
  "authentication": {
    "enabled": true,
    "authority": null,
    "defaultAdminUsername": "admin"
  }
}
```

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| enabled | bool | true | Whether authentication is enforced. See [Turning authentication off](#turning-authentication-off) |
| authority | string | null | External OAuth authority URL |
| externalAdministratorClaim | object | null | Opt-in claim `type` and `value` that grants administrator privilege to external-authority callers. See [Administrator privilege with an external authority](#administrator-privilege-with-an-external-authority) |
| externalApplicationClaim | object | null | Claim `type` and `value` that an external authority puts only on tokens issued to an application itself. Required for federation application lists with an external authority. See [Applications with an external authority](#applications-with-an-external-authority) |
| audience | string | "chronicle" | Required audience for external-authority access tokens |
| requireHttpsMetadata | bool | true | Require HTTPS when retrieving external-authority metadata |
| enforceAdministratorPolicyForOperations | bool | false | Opt in to administrator enforcement for System-store operational recovery and kernel-scoped administrator-policy operations instead of auditing would-be denials. The default becomes true in the next major release |
| enforceDestructiveOperations | bool | false | Opt in to refusing non-administrators destructive operations on the System store or at kernel scope, and compliance key operations beyond the requested event store. The default becomes true in the next major release; independent checks still apply |
| enforceStoreEntitlements | bool | false | Require explicit event store entitlements for store-scoped capabilities, including compliance operations. When off, decisions are audited only |
| eventStoreAccess | array | [] | Explicit event store grants for issuer-qualified external principals |
| defaultAdminUsername | string | "admin" | Default admin username created on first startup when `adminUser` is not configured |
| initialAdminSetupToken | string | null | Optional operator-provided token for initial password setup; use secret management |
| http | object | `{ "mode": "Chronicle" }` | How Workbench and HTTP API callers sign in. gRPC clients are not affected. See [Workbench sign-in through a reverse proxy](#workbench-sign-in-through-a-reverse-proxy) |

## Explicit event store grants

Use `authentication.eventStoreAccess` to grant an external principal access to ordinary event stores. The list is empty by default. `enforceStoreEntitlements` defaults to `false` (audit only); enable it to require these grants. Grants do not grant administrator privilege or cover the `System` store.

> **Warning:** Do not enable store entitlement enforcement for workloads that use event store subscriptions until the remaining
> subscription provenance work is complete. Drain in-flight imports before enabling enforcement: imports started before the
> upgrade have no recorded caller.

| Property | Default | Requirement |
| --- | --- | --- |
| `issuer`, `subject` | empty strings | Both must be nonempty and identify the exact principal; issuer-wide grants are not supported |
| `isClient` | `false` | Set to `true` when `subject` is a client identifier rather than a token subject |
| `eventStore`, `allEventStores` | `null`, `false` | Set exactly one: an ordinary store name, or `allEventStores: true` with `eventStore` omitted |
| `namespace` | `null` | Omit for every namespace, or supply a nonempty namespace name |
| `access` | `None` | Supply a nonempty combination of `Read`, `Append`, and `Manage`; no other flags are accepted |

```json
{
  "authentication": {
    "enforceStoreEntitlements": true,
    "eventStoreAccess": [
      {
        "issuer": "https://identity.example.com",
        "subject": "orders-service",
        "isClient": true,
        "eventStore": "Orders",
        "access": "Read, Append"
      }
    ]
  }
}
```

For clients created by Chronicle's internal authority, use the same store-scope fields in each [bootstrap client's `eventStores`](client-bootstrap.md) list instead. Invalid principal or scope entries fail startup. When using the internal authority, an external issuer that cannot match produces a warning.

## Password sign-ins

New passwords must contain at least eight characters, whether chosen through Chronicle commands or the Identity API. Existing configured administrator passwords remain accepted; a shorter bootstrap password produces a warning without logging the password.

Failed password sign-ins are throttled per node by normalized username/address, with a separate, higher username-wide ceiling across addresses. IPv6 addresses share a /64 bucket, and IPv4-mapped IPv6 addresses use their IPv4 address. The password grant, `/api/security/login` and `/identity/login` share the same throttle. A successful check clears the username counter and its current address bucket. Configure these values under `Cratis:Chronicle:Authentication:SignInThrottling`:

| Property | Default | Description |
| --- | --- | --- |
| MaxFailedAttempts | 5 | Failures per username/address before lockout; set to 0 to disable throttling |
| MaxFailedAttemptsPerUsername | 50 | Username-wide failure ceiling across addresses; values at or below MaxFailedAttempts are treated as MaxFailedAttempts plus one |
| WindowSeconds | 300 | Window for counting failures |
| LockoutSeconds | 300 | Duration before password checks can resume |
| MaxTrackedEntries | 10000 | Maximum counters in each of the username and username/address tables per node |

Per-address lockout is the primary control. Failures reported for an already locked address do not advance the username-wide counter. The username-wide ceiling defaults to ten times the default per-address allowance and limits address rotation; reaching it temporarily denies that username from every address. A higher ceiling reduces the ability of one address to affect other callers, at the cost of allowing more attempts from rotating addresses. Keep the ceiling substantially above the per-address limit when tuning these settings.

Expired entries are reclaimed on access. Each table admits new counters at capacity by replacing the oldest unlocked counter, or the oldest locked counter if all are locked. Capacity alone never locks out an untracked user. This bounds storage to twice `MaxTrackedEntries` counters; capacity pressure can shorten a counter's retention, including a lockout when all retained counters are locked. Positive windows, durations and capacity are required; values below one are treated as one. Throttling is in memory, so restarting clears it and multiple nodes each have their own allowance. Client-credentials grants are validated separately by OpenIddict and are not covered by password sign-in throttling.

Behind an ingress, configure ASP.NET Core `ForwardedHeaders` with trusted proxies or networks before relying on distinct client IPs. Without trusted forwarded headers, callers sharing a proxy also share its address and therefore the same per-username allowance. Do not trust forwarded addresses from arbitrary callers.

## Administrator authorization

Administrator privilege is separate from a user account. The `Administrators` service lets an existing
administrator grant or revoke that privilege and list active administrators. The last active administrator
cannot be revoked or removed. These management operations always enforce the `Chronicle.Administrator`
policy when authentication is enabled; audit mode below does not weaken them.

Only authenticated users issued by Chronicle's internal authority can pass that policy. Their principal
must carry `chronicle_principal=user`, and the authoritative System roster must still grant the privilege
to an active user. An application or client-credentials token never receives this marker and cannot become
an administrator, even if its subject happens to match an administrator's user identifier. External-authority
principals are denied unless `externalAdministratorClaim` is configured; see
[Administrator privilege with an external authority](#administrator-privilege-with-an-external-authority).

User tokens issued before this marker was introduced must be refreshed or obtained again. Existing cookie
or Identity bearer sessions without the marker must sign in again. Privilege is checked against the roster
on each call, not cached in the token or inferred from the administrator read-model projection.

### Enforcement for existing operations

Existing user/application management commands, job stop/resume/delete operations, observer recovery
operations, and development-only kernel reset use `Chronicle.Administrator.Operations`.
System-store reads and operations always require an administrator, regardless of
`EnforceAdministratorPolicyForOperations`. See [The System event store](../system-event-store.md) for recovery guidance.
For the remaining administrator-policy operations, `EnforceAdministratorPolicyForOperations` defaults to
`false`, preserving audit mode in this minor release: operations that would fail the administrator check
log a warning and continue under their existing authentication requirements. `EnforceDestructiveOperations`
also defaults to `false`. When either flag is false, including when unset, Chronicle logs a startup warning
naming the flag and stating that its default becomes enforcing in the next major release. Set the flags to
`true` to opt in now. Each would-deny warning names
the caller kind (`user`, `app`, or `anonymous`) and operation, without token, secret, or command-property
contents. Audit mode does not grant administrator privilege.

Review those warnings before opting in to enforcement. For example:

```json
{
  "authentication": {
    "enabled": true,
    "enforceAdministratorPolicyForOperations": true
  }
}
```

Store-routed operations require administrator privilege when targeting `System` (case-insensitive), even
with enforcement disabled. With enforcement enabled, security management and kernel reset have no event-store property and always count as
System operations. Operations on application stores remain available without administrator privilege.
Self-service password changes and anonymous bootstrap endpoints keep their existing behavior.

Queries under `Chronicle.Administrator.Operations` use the registered query method and its bound
`eventStore` argument, including a declared default, to select the same scope as commands. Queries
without a bindable store parameter are kernel-scoped, as are commands whose `EventStore` is null,
empty, or whitespace. Destructive queries, including the constraint reindex capability probe, honor
`EnforceDestructiveOperations` independently of the broader switch. An unresolved query, ambiguous
store declaration, or invalid required store argument is refused even in audit mode; unrelated
arguments cannot change its scope. Ordinary application stores remain outside this administrator check.

When authentication is disabled, administrator checks allow all callers and the server logs a startup
warning. Do not use authentication-off mode on a reachable server.

### Administrator privilege with an external authority

When `authority` is set, you can opt in to granting administrator privilege to callers whose external-authority
token carries one exact claim. Nothing is mapped by default, so existing deployments are unchanged.

```json
{
  "authentication": {
    "authority": "https://identity.example.com",
    "externalAdministratorClaim": {
      "type": "roles",
      "value": "chronicle-admin"
    }
  }
}
```

The environment-variable form is `Cratis__Chronicle__Authentication__ExternalAdministratorClaim__Type` and
`Cratis__Chronicle__Authentication__ExternalAdministratorClaim__Value`.

- Both the claim type and value are matched exactly, case-sensitively, against the whole value.
- A JWT array claim matches when any element equals the value.
- Space-delimited `scp` or `scope` strings are not split.
- Nested claims such as Keycloak `realm_access.roles` do not match. Configure the identity provider to emit a flat claim.
- The JWT name (for example `roles`) matches even though .NET maps it to the role URI. Configuring the URI matches every claim mapped to it.
- Only tokens validated against `authority` count. Cookie and Identity sessions never match.
- The mapping applies to user and application (client-credentials) tokens alike.
- The claim is evaluated per request from the token, so revocation takes effect when the token expires. Keep token lifetimes short and use an administrator-controlled role claim.
- Mapped administrators are not roster members: they do not appear in `AllAdministrators`, cannot be granted or revoked there, and do not count for the last-administrator rule.
- A malformed mapping, or a mapping without `authority`, fails startup, even when authentication is disabled. A valid mapping has no effect while authentication is disabled, and the server logs a warning.
- A configuration change requires a restart.
- Workbench browser sessions use Chronicle's cookie login, so they gain administrator privilege only when requests carry the external bearer token, for example through an authenticating reverse proxy.

### Applications with an external authority

When `authority` is set, the client ids listed in `Federation:Enrollment:Applications` and
`Federation:Hosted:Applications` are granted their capability only when the token also carries the claim
configured in `externalApplicationClaim`. Configure a claim that your identity provider issues only on tokens
for the application itself, such as a client credentials token, and never on a token issued on behalf of a user.
For Microsoft Entra ID, add the optional access-token claim `idtyp` and use the value `app`.
Without `externalApplicationClaim`, the lists grant nothing with an external authority, and the kernel logs a
warning at startup. With Chronicle's own authority the setting is not used.

```json
{
  "authentication": {
    "authority": "https://identity.example.com",
    "externalApplicationClaim": {
      "type": "idtyp",
      "value": "app"
    }
  }
}
```

The environment-variable form is `Cratis__Chronicle__Authentication__ExternalApplicationClaim__Type` and
`Cratis__Chronicle__Authentication__ExternalApplicationClaim__Value`.

- Type and value are matched exactly and case-sensitively.
- The client id and the claim must come from the same token validated against `authority`.
- A malformed setting, or the setting without `authority`, fails startup.
- A change requires a restart.

## Authentication behind an HTTPS reverse proxy

With `tls.enabled=false`, the Chronicle backend listens using cleartext HTTP/2 only. Authentication in this topology requires an explicit HTTPS **external** `authentication.authority`; startup fails if it is missing or not HTTPS. The internal OpenIddict authority cannot safely derive a public issuer from a cleartext backend, so Chronicle does **not** serve `/connect/token` in h2c mode. OpenIddict never waives its HTTPS requirement based on certificate settings.

Authenticated h2c currently works for callers that obtain a bearer token from the external authority themselves and attach it to HTTP or gRPC requests, and for Workbench browser sessions using Chronicle's cookie login. The .NET SDK's built-in ClientCredentials mode cannot use an external authority: it always requests a token from Chronicle's `/connect/token`, which is absent in this topology. There is no SDK token-endpoint setting to change this. Do not use that mode for an authenticated h2c backend until SDK support is added.

The proxy must forward all Chronicle-bound traffic using h2c and overwrite any client-supplied `X-Forwarded-For` and `X-Forwarded-Proto` headers with the actual client IP and public HTTPS scheme. Configure [trusted reverse-proxy addresses or networks](tls.md#trusted-reverse-proxies) so only that proxy can change the scheme seen by HTTPS-sensitive middleware (including antiforgery) and the effective client IP. Restrict direct connections to the backend. Do not expose the h2c port publicly.

## Workbench sign-in through a reverse proxy

With authentication on, Chronicle authenticates two kinds of callers. gRPC clients use their client ID and secret, and Workbench users sign in with a username and password. A reverse proxy that already handles sign-in for your web applications can take over the Workbench part. Examples are oauth2-proxy, Pomerium, or a Traefik or nginx forward-auth setup. Clients still have to present their credentials.

Set `authentication.http.mode` to `TrustedProxy`. The proxy authenticates the user and forwards who they are in request headers, and Chronicle accepts those headers from the proxy:

```json
{
  "authentication": {
    "enabled": true,
    "http": {
      "mode": "TrustedProxy",
      "trustedProxy": {
        "sharedSecret": "<from your secret store>",
        "administratorGroup": "chronicle-admins",
        "signOutUrl": "/oauth2/sign_out"
      }
    }
  }
}
```

The header defaults match oauth2-proxy, so with oauth2-proxy you usually only set how Chronicle recognizes the proxy, the administrator group and the sign-out URL. In oauth2-proxy, enable `--set-xauthrequest` or `--pass-user-headers`. Have the ingress or proxy add the shared secret header, for example with a Traefik headers middleware or an nginx `proxy_set_header`.

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| http.mode | string | `Chronicle` | `Chronicle` signs Workbench users in with a username and password. `TrustedProxy` accepts the user a trusted reverse proxy forwards |
| http.trustedProxy.knownProxies | IP address list | empty | Addresses of the proxies whose identity headers are trusted |
| http.trustedProxy.knownNetworks | CIDR range list | empty | Networks containing the proxies whose identity headers are trusted. Every peer in a range can claim to be any user |
| http.trustedProxy.trustLoopback | bool | false | Trust a proxy that connects over loopback, such as a sidecar in the same pod or container |
| http.trustedProxy.userHeader | string | `X-Forwarded-User` | Header carrying the user's stable identifier. A request without it is not signed in by the proxy |
| http.trustedProxy.emailHeader | string | `X-Forwarded-Email` | Header carrying the user's email address |
| http.trustedProxy.nameHeader | string | `X-Forwarded-Preferred-Username` | Header carrying the name shown for the user. Falls back to the user identifier |
| http.trustedProxy.groupsHeader | string | `X-Forwarded-Groups` | Header carrying the user's comma-separated groups |
| http.trustedProxy.administratorGroup | string | null | Group whose members are Chronicle administrators. When not set, **every** user the proxy signs in is an administrator, and the server logs a warning at startup |
| http.trustedProxy.issuer | string | `chronicle:proxy` | Issuer recorded for proxy users in audit records and access decisions. Must differ from `chronicle:local` and from the configured `authority` |
| http.trustedProxy.sharedSecret | string | null | Secret the proxy sends to prove it is the proxy, wherever it connects from. Store it with your secret management |
| http.trustedProxy.sharedSecretHeader | string | `X-Chronicle-Proxy-Secret` | Header carrying the shared secret |
| http.trustedProxy.signOutUrl | string | null | Where the Workbench sends a user who signs out, for example the proxy's sign-out endpoint. Either an absolute HTTP(S) URL or a path starting with `/`. When not set, the Workbench shows no **Logout** option |

### What changes, and what does not

- **gRPC clients are not affected.** Chronicle never reads the proxy headers on a gRPC call, so a client still needs a valid client ID and secret, and `/connect/token` keeps issuing tokens to clients.
- **Workbench users are signed in by the proxy.** The Workbench skips its login page. Chronicle turns off every way a user could sign in with a password and bypass the proxy. It does not serve `/identity/*` or `/api/security/login`, `/connect/token` refuses the password grant, and Chronicle sign-in cookies issued earlier are no longer accepted. Tools that signed users in with a password, such as the CLI, need client credentials in this mode.
- **No sign-in click.** When the Workbench has no proxy session, its background requests cannot follow the proxy's redirect to its sign-in. The Workbench then navigates the page to the proxy once, so the proxy can sign the user in, and only shows a message with a **Sign In** button if that did not help within a minute (which means the proxy signed the user in but Chronicle still refused them).
- **No admin password or setup token is needed.** Because the proxy establishes who every user is, there is nothing to set up: Chronicle never asks for an initial administrator password, never shows the **Set Admin Password** screen, and never logs an initial administrator setup token. Leave `adminUser.password` and `initialAdminSetupToken` unset. If a user ever reaches the login page — because their proxy session is missing or expired, or Chronicle rejected the forwarded identity — the Workbench shows a message and a **Sign In** button that sends them back through the proxy, not its own password form.
- **Grants still have a local administrator.** Chronicle still creates the deterministic bootstrap administrator so administrator grants and recovery keep working; it simply has no password and cannot sign in with one, which is harmless because password sign-in is turned off anyway.
- **Event store access.** A proxy user can work with ordinary event stores in the same way as a Workbench user who signs in with a password.
- **Administrator access.** A proxy user is an administrator when they are in `administratorGroup`, or always when no group is configured. The Workbench's administrator roster does not apply to proxy users.
- **Request protection.** Chronicle still requires the Workbench's antiforgery token on state-changing requests from proxy users, because the proxy's browser session is sent with every request just like Chronicle's own cookie. When an authenticated request has no proxy identity — a missing or expired proxy session, or one Chronicle rejected — the antiforgery endpoint answers `401`. That is by design, not a sign-in defect; the browser is sent back through the proxy to re-establish the session rather than shown Chronicle's own login.

The mode has no effect when `authentication.enabled` is `false`.

### How Chronicle recognizes the proxy

Chronicle accepts the headers only from a proxy it recognizes. It recognizes the proxy by a shared secret, by its address, or by both:

| Configured | Chronicle accepts the headers when |
| --- | --- |
| `sharedSecret` only | the request carries the secret, wherever it comes from |
| Address trust only (`knownProxies`, `knownNetworks`, `trustLoopback`) | the peer that opened the connection is one of those addresses |
| Both | the request carries the secret **and** comes from a trusted address |
| Neither | startup fails |

In Kubernetes and other platforms where addresses change, use `sharedSecret`, kept in a Kubernetes Secret. Add address trust as well when the proxy has a stable address, so a leaked secret isn't enough on its own.

The address list is deliberately separate from [`forwardedHeaders`](tls.md#trusted-reverse-proxies). A peer trusted to report the client's address is not automatically trusted to say who the user is. Loopback is not trusted unless you turn it on, because every process on the host, and every `kubectl port-forward`, connects over loopback too. Turn on `trustLoopback` only when the proxy runs as a sidecar and nothing else on the host can reach Chronicle.

If identity headers arrive without the secret or from an untrusted peer, the request is refused rather than treated as anonymous. Chronicle checks the connection's own address, not the client address the proxy reports, and that holds even with `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. If a header is sent more than once, Chronicle ignores it.

To keep this safe:

- **The proxy must remove these headers from incoming requests** before adding its own. Otherwise a user can forge them by sending them to the proxy.
- **Prefer `knownProxies` and keep networks narrow.** Every peer in `knownNetworks` can claim to be any user. If other workloads share that network, set `sharedSecret` as well, so only the proxy is accepted. The server logs a warning when `knownNetworks` is set without a shared secret.
- **Treat the shared secret like a password.** Anyone who has it can claim to be any user. Rotate it the same way you rotate other secrets.
- **Clients still connect directly.** Chronicle keeps serving gRPC on its single port, so network policy can't block that port. The shared secret and the address check are what keep the headers safe.

## Turning authentication off

Setting `enabled` to `false` removes authentication from the server entirely. There is no token authority, no
`/connect/token` endpoint, no identity endpoints and no bootstrap admin user, and every gRPC service and HTTP
endpoint answers anonymously. A client connects to it with `auth=none` in its connection string:

```text
chronicle://localhost:35000?auth=none
```

**This is only for a Chronicle that is not reachable as a server.** It exists for an instance embedded in a
single container or process, talking to its own client over loopback, thrown away with the process — a play
sandbox, a disposable test host. There the credential exchange protects nothing and costs every client
seconds of cold start: acquiring the first access token takes 1.9 seconds on an unconstrained machine and 3.7
under a half-core container limit, almost all of it warming the token endpoint's request pipeline.

Anywhere a network can reach the server, leaving this off publishes the whole event store — every event, every
read model, every management operation — to anyone who can open a socket to it. It is not a development
convenience to be left on by accident; treat it as part of the deployment topology.

Setting Arc's `RequireAuthenticationByDefault` does not close it: the setting has no effect on kernel operations,
so with `enabled` set to `false` they are open to anyone who can reach the server.

A client using `auth=none` against a server that does enforce authentication fails every call as
unauthenticated. Note also that a connection string with *no* credentials does not mean this — it still
performs a client-credentials exchange using the development credentials, which is what it has always done.
`auth=none` is the explicit form.

## Admin user bootstrap

Chronicle supports pre-configuring the initial admin user's credentials at startup via configuration or secrets management. This is useful for automated or container-based deployments where going through the Workbench's interactive password setup flow is not practical.

### How it works

1. `adminUser.username` takes precedence over `defaultAdminUsername`; an empty or whitespace-only override uses the default. Existing users are matched case-insensitively, preserving their deployed identifiers.
2. A new administrator uses one deterministic identifier across silos. Creation and initial password events use event-source and event-type concurrency checks: concurrent startup cannot append the same bootstrap step twice.
3. A configured password initializes only an administrator without existing credentials. A restart can resume incomplete initialization, but never overwrites a password that has already been set.
4. Without a configured password, setup requires the token from the server logs or `initialAdminSetupToken`, and matching password confirmation. Only the configured administrator can be initialized. Once credentials exist, including temporary credentials from older deployments, anonymous setup is rejected.
5. Creation and password operations wait for the persisted user state. Append failures or a projection that does not complete are reported instead of returning successful setup. A completion timeout does not undo an accepted event; inspect the user state before retrying.

Keep administrator configuration consistent across silos. Changing the bootstrap username is not an account-rename mechanism. Restrict network access until interactive initial setup has completed, or supply the initial password through your secret mechanism.

### Interactive initial setup

Interactive initial setup applies only to `Chronicle` HTTP authentication. In [`TrustedProxy`](#workbench-sign-in-through-a-reverse-proxy) mode the proxy signs users in, so there is nothing to set up: no setup token is logged and the Workbench never shows the **Set Admin Password** screen.

If no administrator password or setup token is configured, Chronicle logs a generated initial setup token when the administrator has no credentials. Copy it into the Workbench setup form with the new password and matching confirmation. Treat the token and the logs containing it as credentials; restrict access to both. Older clients that do not send a setup token cannot complete initial setup.

For automated deployments, supply `authentication.initialAdminSetupToken` through your secret mechanism (`Cratis__Chronicle__Authentication__InitialAdminSetupToken`), or configure `adminUser.password` to avoid interactive setup entirely. Keep the token consistent across silos. Configured tokens are never logged; startup instead indicates that the configured token is required. Generated tokens use the shared data-protection key ring and remain usable across restarts while the administrator is unconfigured. Remove configured setup tokens after successful setup; they cannot replace credentials once a password exists. No setup token is logged when a password has been configured or the administrator has logged in.

### Administrator privileges and recovery

Administrator privilege is stored separately from user documents. Creating or logging in as a user named `admin` does not confer it. New bootstrap grants privilege to the deterministic initial administrator. User replay and stale user-document updates do not overwrite privileges.

On upgrade, Chronicle runs a one-time provenance migration. It reads the lowest-sequence `InitialAdminUserAdded` in the system event log, checks that event's username against the configured administrator username case-insensitively, requires an existing active user for its event source, and rejects provenance if that source has a later `UserRemoved`. This preserves proven legacy administrators with random identifiers. It does not choose a later matching bootstrap event or infer privilege from a username, deterministic identifier, or successful login alone.

The migration records either a proven outcome (granting `UpgradeProvenance` only if no grant history exists), or an unproven outcome with no grant and a warning. An unproven outcome is not retried automatically. Verified grants and revocations remain authoritative across restarts.

Roster grants, revocations and migration markers require kernel proof. Public System-store writes are rejected, including redaction and revision. A roster-family event on its reserved source counts in every stream. A missing or unreadable proof, a revised slot or a redaction tombstone suspends all administrator privileges until server-local `administratorRecovery` appends a verified grant with a fresh nonce. Earlier grants do not remain effective when a later slot cannot be verified. Ordinary management grants cannot restore suspended privileges.

Once any roster slot fails verification, automatic bootstrap and upgrade grants remain disabled for that history, even after recovery. Unsigned historical grants and migration markers are not grandfathered: deployments containing them require operator recovery. An older installation with no roster history may still use the one-time provenance migration described above.

The proof uses the deployment's existing Data Protection provider and `Chronicle` application name. Persist and share its key ring across every silo and retain historical keys for the lifetime of the roster history. Normal key rotation retains old proofs. Key deletion, key revocation, restoring a different key ring, or changing the application name can make historical proofs unreadable and suspend administrator privileges. Restoring readable keys permits verification again; otherwise use server-local recovery with a fresh nonce, not automatic bootstrap. Do not log or disclose key material or protected proofs.

When upgrading from a version before 19.115.0, stop all nodes, or keep public client traffic off the cluster until every node runs 19.115.0.

Authorization and the `AllAdministrators` query replay the authoritative roster on every read, including unchanged tails. The eventual administrator projection is not an authorization source. In-place storage mutations do not trigger that projection; it can remain stale until a later roster event, while authoritative reads already fail closed.

If the guarded roster append fails, startup stops rather than running without a durable administrator decision. Concurrency conflicts trigger retries, with at most eight append attempts; exhausting those attempts also stops startup. The `AdministratorInitializationFailed` error records the cause and recovery action. Check the System event-log storage connection, availability, and write permissions. If the roster keeps changing, stop competing roster writers before restarting the servers. Do not bypass the concurrency guard or edit the administrator projection directly. After storage is healthy, restart with the same configuration; persisted migration outcomes and consumed recovery nonces remain authoritative. If there is still no active administrator, follow the server-local recovery procedure below with a new nonce.

To recover an unproven deployment or one without an active administrator:

1. Identify an existing active user. Recovery does not create or reactivate users.
2. Configure `authentication.administratorRecovery` consistently on all silos, using a new nonce for this request:

   ```json
   {
     "authentication": {
       "administratorRecovery": {
         "username": "operator",
         "nonce": "recovery-2026-10-28-unique-request",
         "force": false
       }
     }
   }
   ```

3. Restart the servers. Recovery runs through the roster coordinator, not through a login or HTTP request. By default it refuses to grant when any active administrator already exists. Set `force` to `true` only when deliberately granting despite an existing active administrator.
4. Confirm the `OperatorRecovery` grant in the system event log. Its evidence includes the nonce, executing host, configuration source, and force flag. Recovery also logs a warning.
5. Remove the recovery configuration from every silo. A consumed nonce never grants again, including after revocation; a later recovery requires a new nonce.

Environment variables use the same configuration path:

```shell
Cratis__Chronicle__Authentication__AdministratorRecovery__Username=operator
Cratis__Chronicle__Authentication__AdministratorRecovery__Nonce=recovery-2026-10-28-unique-request
Cratis__Chronicle__Authentication__AdministratorRecovery__Force=false
```

Updated nodes serialize administrator removals and revocations through one guarded roster. Removing the last active administrator fails the command with the error "The last active administrator cannot be removed." Removing another administrator appends its privilege revocation and user removal in one guarded batch. A legacy `UserRemoved` is also interpreted as revocation, but older nodes do not enforce the last-administrator guard: upgrade every writer before relying on it. If an older node removed the only active user, add a user first, then use administrator recovery to grant it the privilege.

This roster does not itself add administrator-only HTTP or gRPC authorization policies. Continue to restrict management access at the deployment boundary; authentication alone is not an administrator permission check.

### Configuration file

```json
{
  "authentication": {
    "adminUser": {
      "username": "admin",
      "password": "a-strong-initial-password",
      "email": "admin@example.com",
      "requirePasswordChangeOnFirstLogin": true
    }
  }
}
```

### Environment variables

```bash
Cratis__Chronicle__Authentication__AdminUser__Username=admin
Cratis__Chronicle__Authentication__AdminUser__Password=a-strong-initial-password
Cratis__Chronicle__Authentication__AdminUser__Email=admin@example.com
Cratis__Chronicle__Authentication__AdminUser__RequirePasswordChangeOnFirstLogin=true
```

### Properties

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| username | string | "" (uses `defaultAdminUsername`) | The admin username. Falls back to `defaultAdminUsername` when empty |
| password | string | "" | The admin password in plaintext. Hashed internally on load |
| email | string | "" | The admin user's email address |
| requirePasswordChangeOnFirstLogin | bool | false | When `true`, the admin can log in but must change their password before continuing |

### `requirePasswordChangeOnFirstLogin`

When this option is `true`:

- The admin user is created with the configured password
- On first login, Chronicle redirects the admin to the password change screen
- The admin must set a new password before accessing the Workbench

## Security considerations

The `password` value should be sourced from a secrets management solution such as Azure Key Vault, Kubernetes Secrets, or Docker Secrets rather than stored directly in `chronicle.json`.

**Key security properties of admin user bootstrap:**

- Credentials are hashed before being appended or persisted. Plaintext configuration values can remain in the process configuration; protect that configuration and never log it.
- Bootstrap never replaces existing credentials. It may finish initialization of an existing administrator that still has no password.

### Browser sessions and request protection

The Workbench uses an HTTP-only, Secure, SameSite=Lax authentication cookie. Serve it over HTTPS, including local reverse-proxy deployments. Authenticated cookie requests using state-changing methods require an antiforgery token, even if the endpoint also permits anonymous callers. Only the login and token-exchange endpoints explicitly bypass this validation.

After signing in, obtain a token with `GET /.cratis/antiforgery` using the authentication cookie. Send the returned `requestToken` as `X-CSRF-TOKEN` on state-changing requests, including `POST /identity/logout`. Refresh it after changing the signed-in identity; do not reuse a token from an earlier session. The Workbench manages this lifecycle automatically. With authentication disabled, the endpoint returns `204` and no request token is required.

Only Identity login and refresh are anonymous. Registration and account-management endpoints require authentication. Bearer-only HTTP and gRPC callers do not require an antiforgery token; explicit bearer credentials take precedence over an ambient browser cookie.

### Token compatibility

Chronicle-issued access tokens now target the `chronicle` audience, and validation requires it. Previously issued tokens without that audience must be reacquired after upgrading. External authorities must issue tokens for the configured `audience` and provide a meaningful subject. Missing or blank authenticated subjects are rejected rather than replaced with random or system identities.

These safeguards do not introduce role-based operator policies or enforce a future restricted-session workflow. `requirePasswordChangeOnFirstLogin` drives the Workbench password-change prompt; it is not an authorization boundary preventing other authenticated API calls.

### Azure Key Vault

```bash
# Store the initial password in Key Vault
az keyvault secret set --vault-name my-vault --name chronicle-admin-password --value "strong-random-password"
```

```bash
# Reference in environment variables
Cratis__Chronicle__Authentication__AdminUser__Username=admin
Cratis__Chronicle__Authentication__AdminUser__Password=@Microsoft.KeyVault(SecretUri=https://my-vault.vault.azure.net/secrets/chronicle-admin-password)
Cratis__Chronicle__Authentication__AdminUser__RequirePasswordChangeOnFirstLogin=true
```

The `@Microsoft.KeyVault(...)` reference is resolved by Azure App Service and Azure Functions when you set it as an application setting — Chronicle does not resolve it. On any other platform the literal text would be used as the value, so inject the resolved secret through that platform's secret mechanism instead, as in the Kubernetes example below.

### Kubernetes Secrets

```yaml
apiVersion: v1
kind: Secret
metadata:
  name: chronicle-admin
type: Opaque
stringData:
  admin-password: "strong-random-password"
---
apiVersion: apps/v1
kind: Deployment
spec:
  template:
    spec:
      containers:
        - name: chronicle
          env:
            - name: Cratis__Chronicle__Authentication__AdminUser__Username
              value: "admin"
            - name: Cratis__Chronicle__Authentication__AdminUser__Password
              valueFrom:
                secretKeyRef:
                  name: chronicle-admin
                  key: admin-password
            - name: Cratis__Chronicle__Authentication__AdminUser__RequirePasswordChangeOnFirstLogin
              value: "true"
```

### Docker Compose

```yaml
services:
  chronicle:
    image: cratis/chronicle:latest
    environment:
      - Cratis__Chronicle__Authentication__AdminUser__Username=admin
      - Cratis__Chronicle__Authentication__AdminUser__Password=${ADMIN_PASSWORD}
      - Cratis__Chronicle__Authentication__AdminUser__RequirePasswordChangeOnFirstLogin=true
```

## Development image

The development image (compiled with the `DEVELOPMENT` preprocessor symbol) supports an additional configuration option for pre-configuring the admin password. This is a legacy mechanism — new deployments should use the `adminUser` section above, which works in all environments.

> **Warning:** `defaultAdminPassword` is only available in the development image (compiled with `DEVELOPMENT` preprocessor symbol) and is removed from production builds at compile time. The password is read from configuration in plain text — use only in isolated development environments. It must never be used in staging or production.

```json
{
  "authentication": {
    "defaultAdminUsername": "admin",
    "defaultAdminPassword": "YourDevPassword"
  }
}
```

You can also configure this through an environment variable:

```shell
Cratis__Chronicle__Authentication__DefaultAdminPassword=YourDevPassword
```

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| defaultAdminPassword | string | "" (empty) | Pre-configured admin password. When set, the admin user is created with this password and the initial password setup flow is skipped. Only available in the development image. |

When `defaultAdminPassword` is set, the admin user is created with the password already hashed and stored, and `requiresPasswordChange` is set to `false`. If the password is not set, the admin user is created without a password and must go through the initial password setup flow.
