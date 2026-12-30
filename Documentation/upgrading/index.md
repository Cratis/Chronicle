---
title: Upgrade Cratis Chronicle
description: Plan a Cratis Chronicle upgrade by checking version boundaries, client compatibility, deployment settings and stored-state changes before you update.
---

Upgrading Cratis Chronicle can affect client APIs, the protocol between clients and the
kernel, deployment settings or stored state. Start with your current and target versions,
then read the changes between them to find the work your application needs.

## Explicit .NET client TLS validation settings

This minor release makes TLS validation configuration explicit without changing the omitted-setting default: the .NET client still skips validation when neither setting is supplied. The next major release will enable validation by default.

- We recommend explicitly setting `skipTlsValidation=false` after configuring certificate trust or a matching pin. Either that setting or `Tls.SkipCertificateValidation=false` requires validation, even on loopback and even if the other setting is `true`.
- For development only, explicitly opt out with `chronicle://localhost:35000?skipTlsValidation=true`. Development images generate an untrusted, self-signed certificate on every start when none is configured, with SANs `localhost`, `chronicle`, `127.0.0.1`, and `::1`.
- Builders preserve omitted settings and explicit `true` or `false` through build/reparse, cloning, and credential helpers. Explicit `true` now remains in serialized connection strings.
- A startup warning is logged when validation is skipped for a remote host or an SRV lookup, not on loopback. With `disableTls=true`, certificate validation does not apply and that warning is suppressed.

See [Client TLS configuration](../configuration/tls) before updating shared connection settings.

## Cluster traffic TLS needs client authentication

From 19.172.0, a kernel with a configured TLS certificate file and MongoDB or SQL clustering encrypts silo and gateway traffic with that certificate, and each node presents it as both a server and a client. If the certificate has an Extended Key Usage extension, it must include both server authentication (`1.3.6.1.5.5.7.3.1`) and client authentication (`1.3.6.1.5.5.7.3.2`), or the nodes cannot connect to each other. Check the certificate, and stop and restart every node together, before you upgrade. See [Certificate requirements](../hosting/configuration/tls.md#certificate-requirements) and [Upgrading to 19.172.0 or later](../hosting/configuration/tls.md#upgrading-to-191720-or-later).

## MongoDB read-model index names

New single ascending read-model indexes in MongoDB, including the `__initialized` marker index, are named `chronicle_ix_<hash>` instead of `chronicle_idx_<stored_path>`. Existing indexes with a matching key, options and collation are kept under their earlier names. Update any index hints or monitoring that refer to the earlier names. See [Read model indexes](../read-models/indexing.mdx).

During a rolling deploy of MongoDB-backed servers, an older node can fail index setup or a replay start once when a new read-model collection is created. Retry the replay, or upgrade with a stop/start. Single-node deployments are not affected.

## External services in 19.283.0

Release 19.283.0 changes how [external services](../external-services/index.mdx) are stored and used. Read this before upgrading a kernel that has services with write operations or credentials.

- **Credentials are encrypted.** The password, token and client secret of a service, the password of a database endpoint and the values of sensitive headers are encrypted with the kernel's [encryption certificate](../hosting/encryption-certificate.md). A **production kernel with no certificate refuses to register a service that carries a credential** (`EncryptionCertificateNotConfigured`), so configure a certificate before the clients register their services. The patch `EncryptExternalServiceCredentials` encrypts what is stored in clear text, once, at startup; with no certificate it logs a warning, leaves the values as they are and does not stop startup, and the next registration by a client encrypts them. See [Credentials are encrypted at rest](../external-services/index.mdx#credentials-are-encrypted-at-rest).
- **`{env:NAME}` values are removed.** An operation that reads a value from the environment of the kernel is refused when the service is registered. A service stored with one keeps its definition and the kernel starts, but writes through that operation fail until the service is registered again without it. Move the value into the [secret store](../hosting/configuration/secrets.mdx) and declare it as a secret header or value.
- **The sink replay default is derived.** Before 19.283.0 a sink replayed unless it said `None`. Now, when the sink does not say, replay is allowed only when every write operation it uses is [idempotent](../external-services/index.mdx#idempotent-operations): `PUT` and `DELETE` are, `POST`, `PATCH` and a gRPC method that does not say so are not. A sink that wrote through such an operation stops being replayable. State the operation idempotent when the service honors the `Idempotency-Key`. Stating `Replay = Allowed` on a sink with a non-idempotent operation is refused at registration.
- **Capture paging.** `Captures:MaximumPages` (default 100) bounds the pages a capture follows. A capture that declares `paging` and reaches the limit fails the poll rather than using a truncated snapshot.
- **Managed identity is off until approved.** `ExternalServices:ManagedIdentity` allows no scope by default; see the [Kernel options](../configuration/chronicle-options.mdx#externalservices-kernel).
- **Rolling upgrade.** A node of an earlier release cannot read an encrypted credential. Register or change services with credentials only after every node runs 19.283.0, and see [Rolling deploy](../hosting/rolling-deploy.md#external-service-credentials).

## Check a release before you deploy it

Before deploying a client release, you can ask the kernel it will connect to whether it would accept the release's event type registrations. See [Check a release against a kernel](../operations/check-a-release-against-a-kernel.md).

## Guides

Start with [Every major version](major-versions.md) and read each row between your current
and target versions. The table distinguishes code changes from stored-state and deployment
changes, so you can identify what needs attention before updating packages or the kernel.

| Your upgrade | Where to start |
|---|---|
| [Across major versions](major-versions.md) | Check the recorded boundaries from 6 → 20, including the replacement releases for 14.0.0 and 17.0.0. |
| [18 → 19](18-to-19.mdx) | Check the .NET binary compatibility change, rebuild requirements and analyzers included from 19.4.8. |

For changes within a major, review the release notes and the deployment guidance below.
In particular, check [reverse-proxy trust](#reverse-proxies-after-the-forwarded-header-security-change)
before upgrading a deployment behind a proxy, and [decimal mappings](#exact-decimals-and-precise-event-schemas)
before relying on exact values in existing SQL read models.

## How to read a Chronicle version

Chronicle follows semantic versioning. A major version permits breaking changes to a
published contract; it does not mean every application needs code changes. Check which
kind of change the upgrade guide describes:

- Wire-contract changes affect the gRPC messages and services clients use to communicate with the kernel.
- Published API changes affect callers of that API, such as a .NET method whose signature changed.
- Observable behavior changes affect how an operation works, even when its signature stays the same.

The kernel, .NET client and contracts packages (.NET, npm, Maven and Hex) are published
from this repository at one version. A breaking change to a .NET API therefore raises the
kernel and contracts package major too, even when the wire contract is unchanged.

The Kotlin/Java, TypeScript, Python and Elixir clients have independent releases in
[Chronicle.Kotlin](https://github.com/Cratis/Chronicle.Kotlin),
[Chronicle.TypeScript](https://github.com/Cratis/Chronicle.TypeScript),
[Chronicle.Python](https://github.com/Cratis/Chronicle.Python) and
[Chronicle.Elixir](https://github.com/Cratis/Chronicle.Elixir). Their version numbers need
not match the kernel's. Read the release notes in your client's repository alongside the
Chronicle upgrade guide, and check its contracts package dependency. Compatibility with
the kernel depends on that wire contract, not matching version numbers; see
[the wire-compatibility handshake](../building-a-client/clustering-and-connection-lifecycle.md#the-wire-compatibility-handshake).

Minor and patch releases must preserve compatibility with existing published contracts,
but they can still change what your build reports. The .NET client's
[code analysis rules](../code-analysis/index.md) can gain diagnostics in any release.
They first reached consuming builds through the client package in 19.4.8.

## Exact decimals and precise event schemas

Upgrade the kernel before expecting the .NET client to register precise schemas for defaulted
concept properties. The client negotiates this support and retains its legacy event schema against
older kernels. Adding metadata for personally identifiable information (PII) or encryption affects
only subsequent appends; review and [redact historical plaintext](../events/redaction.mdx) if necessary.

Replay existing SQL read models that carry decimal properties before relying on the new decimal
column mapping. The migrator does not alter their existing columns in place. See
[Exact decimal values](../events/schema-representation.mdx#exact-decimal-values) for provider mappings, legacy doubles and the
SQL Server scale limit.

## Stored schema annotations from .NET 11 clients

Upgrade the kernel before clients that emit different schema annotations. Registration tolerates annotation
differences but does not clean up annotations already stored. To inspect and explicitly normalize schemas
written by older clients, follow [Clean up stored schema annotations](../operations/schema-annotation-cleanup.md).
Cleanup preserves titles, descriptions, constraints, generations, migrations, and event content.

## Reverse proxies after the forwarded-header security change

Chronicle now trusts `X-Forwarded-For` and `X-Forwarded-Proto` only from loopback or configured
proxy addresses. Previous builds accepted those headers from any peer. What you need to change
depends on the listener:

- With a TLS main listener behind a non-loopback proxy, the kernel still sees HTTPS, so HTTPS checks
  continue to pass. Without a trusted-proxy setting, `RemoteIpAddress` becomes the proxy's IP;
  this affects client-IP logs and telemetry only. Set `forwardedHeaders.knownProxies` to the
  immediate proxy IP or `forwardedHeaders.knownNetworks` to its restricted source CIDR if you
  need the original client IP.
- With a cleartext HTTP/2 (h2c) main listener, or a non-exclusive cleartext health port behind an
  HTTPS proxy, configure trust for the immediate proxy before upgrading. Otherwise forwarded HTTPS is ignored and
  Workbench cookie mutations can fail antiforgery validation because the request looks like HTTP.

The proxy must overwrite incoming forwarded headers rather than pass through values supplied by
clients. Trust `X-Forwarded-Proto` only from a proxy whose public side is HTTPS. See
[Trusted reverse proxies](../hosting/configuration/tls.md#trusted-reverse-proxies) for the
configuration and environment-variable names.

The documented Docker Compose deployment connects directly to Chronicle, so it needs no proxy
setting. Aspire Composition runs YARP in a container and exposes **HTTP** at `localhost:9876`.
Do not trust its forwarded `http` scheme while it fronts Chronicle's TLS listener: that would
make Workbench cookie mutations fail antiforgery validation. Its container source IP matters
only if you later put an HTTPS endpoint in front of YARP.

## Upgrading across several majors

Read every intervening major boundary in order, even if you plan to jump directly to your
target version. Skipping a release does not skip its stored-state changes; follow the
instructions for each affected boundary in [Every major version](major-versions.md).

Chronicle's wire-compatibility gate checks that a build still serves released minor-version
contracts within its major's declared compatibility range. Compatibility across a major
boundary is not covered by that check, so review the guide before changing the kernel and clients.

## Events you already stored

Changing your application's event schemas is a separate task from upgrading Chronicle.
Use [Migrations](../migrations/index.md) to define schema generations and the transformations
between them. For stored-layout changes required by a Chronicle upgrade, follow the
version-specific guide rather than treating them as application event migrations.
