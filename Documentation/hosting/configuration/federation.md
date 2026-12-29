---
title: Configure federation in Cratis Chronicle Server
description: "Exchange public events between Chronicle instances across networks with a producer grant, a consumer binding and a mutual-TLS listener with pinned certificates."
---
Federation lets separate Chronicle instances exchange public events across networks. The consuming kernel dials the producing kernel and pulls from its outbox into a local inbox, so the consumer needs no inbound port. Consumer code does not change: the implicit and explicit subscriptions you already write decide which event types arrive.

Federation is off by default. The main port (35000) is never used for it, because it carries the Workbench, the client API and administrative operations. Federation is served on its own port, with its own certificate, and exposes nothing else. The design is recorded in [decision 0027](https://github.com/Cratis/Chronicle/blob/main/decisions/0027-secure-event-store-federation.md).

## How it fits together

| Side | Owns | Where it is configured |
| --- | --- | --- |
| Consumer | Which event types a service wants, from which logical source | Code: `[EventStore("service-name")]` or an explicit subscription, unchanged |
| Consumer | Which physical peer a logical source name means: endpoint, pinned server certificate, client certificate name | A **binding**, in configuration or at runtime |
| Producer | Which peer may read which event store and namespaces, and which event types | A **grant**, in configuration or at runtime |

A link is one direction. Two services consuming each other are two links, each with its own grant, binding, cursor, rate limit and revocation. There is no handshake: the producer operator configures the grant and the consumer operator configures the binding independently. Neither side can widen the other's boundary.

## Enable the listener

| Setting | Environment variable | Default | Meaning |
| --- | --- | --- | --- |
| `federation.enabled` | `Cratis__Chronicle__Federation__Enabled` | `false` | Opens the federation listener and runs consumer bindings. Setting it to `false` is a kill switch for every link |
| `federation.port` | `Cratis__Chronicle__Federation__Port` | `35100` | Port of the listener. Must differ from the main and health ports |
| `federation.certificatePath` | `Cratis__Chronicle__Federation__CertificatePath` | none | PKCS#12 certificate the listener presents. There is no fallback to the main [TLS certificate](tls.md#certificates-the-kernel-uses) |
| `federation.certificatePasswordPath` | `Cratis__Chronicle__Federation__CertificatePasswordPath` | none | Path to a file holding the certificate password |
| `federation.limits.maxBatchSize` | `Cratis__Chronicle__Federation__Limits__MaxBatchSize` | `500` | Events returned by one pull |
| `federation.limits.maxEventsPerSecond` | `Cratis__Chronicle__Federation__Limits__MaxEventsPerSecond` | `5000` | Per-link event rate |
| `federation.limits.maxBytesPerSecond` | `Cratis__Chronicle__Federation__Limits__MaxBytesPerSecond` | `16777216` | Per-link content bandwidth |
| `federation.limits.maxBatchBytes` | `Cratis__Chronicle__Federation__Limits__MaxBatchBytes` | `16777216` | Content bytes in one batch a dialer delivers. A larger batch ends the call with a denial and nothing of it is appended |
| `federation.limits.maxEventContentBytes` | `Cratis__Chronicle__Federation__Limits__MaxEventContentBytes` | `1048576` | Content bytes in one event a dialer delivers. A larger event is handled like a larger batch |

Chronicle refuses to start when federation is enabled without a certificate or when the port collides with another listener. Passwords are read from a file, never configured inline, so no secret appears in configuration, logs or the audit trail.

## Set up a producer grant

A grant states which peer, identified by the pin of its client certificate, may read which event store and namespaces. Compute a pin from a certificate with:

```shell
openssl x509 -in client.crt -pubkey -noout | openssl pkey -pubin -outform DER | openssl dgst -sha256 -binary | base64
```

Write it as `sha256:<base64>`. In configuration:

```json
{
  "Cratis": {
    "Chronicle": {
      "Federation": {
        "Enabled": true,
        "CertificatePath": "/certs/federation.pfx",
        "CertificatePasswordPath": "/certs/federation.pw",
        "Grants": {
          "billing": {
            "ClientPin": "sha256:Q2XbWbpBEd7s7WeD0d9HzCPpwNZUtueSrvq7U97pFGQ=",
            "EventStore": "orders",
            "Namespaces": ["Default"],
            "AllPublic": true
          }
        }
      }
    }
  }
}
```

`AllPublic` covers every public event type. Set `AllPublic` to `false` and list `EventTypes` to grant specific types. Either way the ceiling is the set of public event types: a private or unspecified type is never delivered, whatever the grant says.

`Grants` is empty by default. Within a grant, `Namespaces` defaults to `["Default"]` and must contain at least one nonempty name; `AllPublic` defaults to `false`, and `EventTypes` to an empty list. Set `ClientPin` and `EventStore`; neither has a usable default. When `AllPublic` is `false`, at least one nonempty `EventTypes` entry is required; an empty selection is rejected.

### Limit a grant to audiences

Applications address an event to an audience with the `audience` named tag, and subscriptions filter on it with `ForAudience(...)`. The audience a subscription asks for is a routing hint chosen by the consumer. To make it an access rule, limit the grant on the producer:

```json
"billing": {
  "ClientPin": "sha256:Q2XbWbpBEd7s7WeD0d9HzCPpwNZUtueSrvq7U97pFGQ=",
  "EventStore": "orders",
  "Namespaces": ["Default"],
  "AllPublic": true,
  "Audiences": ["billing"]
}
```

With `Audiences` set, only events whose `audience` named tag equals one of the listed values cross; events for other audiences and events without an audience stay behind, and the cursor still moves past them. Without `Audiences` nothing changes. The same list exists on a hosted policy entry (`SetFederationPolicy`, `FederationPolicyEntry.Audiences`), so each direction of a link is restricted on its own. A change takes effect on the next pull and is recorded as a `FederationGrantSet` or `FederationPolicySet` event with the identity that acted.

Named tags travel with every federated event, and the event in the consumer's inbox carries the same named tags it had in the producer's outbox, so `ForAudience(...)` subscriptions on a federated source match as they do inside one kernel. A peer that predates named tags sends none: a subscription that filters on named tags then receives nothing, and no event leaks.

### Let event types carry personal data

By default an event whose type carries protected properties is never forwarded. List the event types that may carry them in `ProtectedEventTypes` on the grant (or on a policy entry) to opt in. See [Personal data across a link](#personal-data-across-a-link).

Grants are changed at runtime through the `SetFederationGrant` and `RevokeFederationLink` commands and the Federation page of the Workbench. Revoking a link stops its delivery at once and does not affect other links. Setting the grant again reinstates it. A consumer retries a denied link every 90 seconds, so a reinstated link resumes within that time.

## Set up a consumer binding

A binding maps the logical source name your code uses to a physical peer.
Chronicle refuses a second binding for the same logical source, target event store, and target namespace.

```json
{
  "Cratis": {
    "Chronicle": {
      "Federation": {
        "Enabled": true,
        "CertificatePath": "/certs/federation.pfx",
        "CertificatePasswordPath": "/certs/federation.pw",
        "Certificates": {
          "billing": { "Path": "/certs/billing-client.pfx", "PasswordPath": "/certs/billing-client.pw" }
        },
        "Bindings": {
          "orders": {
            "LogicalSource": "orders-service",
            "Endpoint": "https://orders.example.com:35100",
            "ServerPin": "sha256:lVTqbnrxIlHRy0QTcY5R94sFNm3PJv5cNUnz3ZbhJMk=",
            "ClientCertificate": "billing",
            "RemoteEventStore": "orders",
            "RemoteNamespace": "Default",
            "TargetEventStore": "billing",
            "TargetNamespace": "Default"
          }
        }
      }
    }
  }
}
```

`ClientCertificate` is the **name** of an entry in `Certificates`, never a secret value. The peer's server certificate is trusted only if its public key matches `ServerPin`. The chain and any certificate authority are ignored.

`Bindings` and `Certificates` are empty by default. In a binding, `RemoteNamespace` and `TargetNamespace` default to `Default`; the other fields shown above have no usable defaults. `Endpoint` must be an absolute HTTPS URI. A referenced certificate needs a `Path` to an existing PKCS#12 file. `PasswordPath` is optional and has no default; set it when the certificate requires a password.

In code nothing changes: an event contract marked `[EventStore("orders-service")]`, or an explicit subscription from `orders-service`, selects the event types. The consumer requests exactly those types, the producer intersects them with its grant, and the events are appended to the `inbox-orders-service` sequence of the target event store.

The producer and consumer event store names must differ, because an event whose origin is the receiving store is rejected to prevent loops.

### Configuration and runtime state

Setting and revoking a grant, and binding and unbinding a peer, need administrator rights on the kernel, and that is enforced for every caller whether or not `EnforceAdministratorPolicyForOperations` is set: a grant decides who reads a store's public events and which protected values are released to them. A grant cannot name the System event store.

Configuration bootstraps the same state the commands manage. Runtime state wins: configuration never overwrites an entry that has runtime history, and never brings back one that was removed or revoked. The Workbench shows where each value came from.

## Operating links

The Federation page in the Workbench lists both sides. Bindings show their state (`Streaming`, `Backoff`, `Denied`, `Idle`, `Disabled`), the last consumed sequence number, the remote tail, the lag and the last error. Grants show the last pull, the events and bytes delivered and how often the link was throttled.

Every change to a binding or grant is an event in the system event log, with the identity that made it. That log is the audit trail. Connections and cursors are visible through the same page.

OpenTelemetry meters `Cratis.Chronicle.Federation` and the kernel meter carry events and bytes delivered, throttled, denied and skipped-protected pulls on the producer, and events pulled, appended, skipped and errors per binding on the consumer.

## Security model

- **A separate listener.** HTTP/2 only, on its own port. Requests to any path outside the federation service are answered with 404, so the Workbench, the API and the client services are unreachable on it. The federation service is in turn refused on every other port.
- **TLS 1.3 only, with a client certificate required.** A client that offers only older versions never completes the handshake, and every route requires a client certificate, except the two public enrollment routes described in [Hosted federation](#hosted-federation).
- **Strangers are turned away first.** The handshake accepts any certificate, because identity is decided afterwards. A call to the federation service from a certificate that was never pinned in a grant and does not chain to this kernel's authority is answered `403` before the request is read, so it costs no routing, no lookups and no memory, and a source address that keeps making such calls (more than 30 in a minute) is answered `429` without being looked at. A peer this kernel knows whose grant or policy was revoked is still answered by the service, with the denied answer described below.
- **Pinned certificates, not a shared authority.** A peer is identified by the SHA-256 hash of its certificate's public key. A certificate issued by the same authority is not enough. With no active grant for a pin, every pull is denied.
- **Grants are bounded by visibility.** A pull returns only public event types that the grant covers and the consumer asked for.
- **At-least-once delivery, deduplicated.** The consumer records the origin event store and source sequence number on each inbox event and resumes from the last one after a restart or reconnect, so a redelivered event is not duplicated. Events whose origin is the receiving store are rejected, so two stores consuming each other cannot loop.
- **Independent links.** A slow, throttled, denied or failing link backs off alone and never blocks another. Pulls are rate limited per link, and a link that exceeds its limit is throttled rather than served.
- **No secrets.** Certificates and passwords are referenced by path or name. Errors recorded in status and logs never contain certificate material, passwords or event content.

### Personal data across a link

Public events should not carry personal data. As a safeguard, the producer never forwards an event whose event type schema carries protected properties (personal data or `[Encrypted]` values) unless the grant or policy entry lists the event type in `ProtectedEventTypes`. Such events are skipped, counted by the `skipped-protected` metric, and the cursor moves past them. This keeps plaintext and key material from crossing an organization boundary by accident.

The opt-in works only for events that the other kernel pulls. A kernel that dials an authority and serves its own events over that connection has no such setting, so it always skips events with protected values. Neither application gets an error; look at the `skipped-protected` metric on the kernel that serves.

When an event type is opted in, the producer releases the protected values with the key of the event's compliance subject and sends them over the mutually authenticated, encrypted link. Keys never cross. The consumer appends the event to its inbox through the normal path, which protects the values again under its own key for the same subject, so the two organizations hold separate copies and erase them independently. Events forwarded this way are counted by the `forwarded.protected` metric. Erasing a subject on one side is not propagated to the other yet; see [decision 0042](https://github.com/Cratis/Chronicle/blob/main/decisions/0042-personal-data-crosses-a-federation-link-only-by-explicit-opt-in.md). Opt in only event types whose consumer protects the same properties, because the consumer must register the event type with its compliance metadata for the values to be protected again.

## Hosted federation

Pinned grants suit two parties who configure each other. An operator that runs applications for many customers cannot hand-pin every one. With hosted federation the kernel is the certificate authority for the links of its customers: an operator creates a one-time enrollment, hands the customer a single code, and the customer's kernel turns it into a certificate. Pinned grants and bindings keep working unchanged, and hosted federation is off unless enabled.

### Enable it on the authority kernel

Hosted federation is served on the federation listener, so enable that first. Then enable the authority and tell it the endpoint customers reach it on:

```json
{
  "Chronicle": {
    "Federation": {
      "Enabled": true,
      "Port": 35100,
      "Hosted": {
        "Enabled": true,
        "PublicEndpoint": "https://federation.example.com:35100",
        "TrustDomain": "example"
      }
    }
  }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `Hosted:Enabled` | `false` | Act as the certificate authority and accept enrollments. |
| `Hosted:PublicEndpoint` | none | The public https endpoint put in every enrollment code. There is no built-in default, so it must be set before an enrollment can be created. |
| `Hosted:TrustDomain` | `chronicle` | The trust domain of the identities issued, lowercase. |
| `Hosted:CertificateLifetime` | 14 days | The lifetime of an issued certificate. |
| `Hosted:EnrollmentLifetime` | 7 days | How long an enrollment code can be redeemed. |
| `Hosted:ListenerCertificateLifetime` | 30 days | The lifetime of the listener certificate the kernel issues itself. |
| `Hosted:RequestsPerMinutePerSource` | 10 | How many requests one source address may make per minute, counted separately for fetching the authority and redeeming, and for renewing. |
| `Hosted:MaxConcurrentEnrollmentRequests` | 16 | How many pre-authentication enrollment requests are served at once. More are refused with `503`. |
| `Hosted:MaxConcurrentRenewalRequests` | 16 | How many renewal requests are served at once. Renewals have a separate pool so anonymous enrollment traffic cannot exhaust renewal capacity; excess requests receive `503`. |
| `Hosted:KeyEncryptionKeyPath` | none | A file holding the key-encryption key that wraps the authority key. Required, see [Provision the key-encryption key](#provision-the-key-encryption-key). |
| `Hosted:PreviousKeyEncryptionKeyPath` | none | The previous key-encryption key, kept readable while keys wrapped under it exist. |
| `Hosted:Applications` | empty | Client ids of applications that may manage hosted federation (enrollments, issued certificates, subject policies and links) and nothing else. See [Let an operator application manage hosted federation](#let-an-operator-application-manage-hosted-federation). With an external authority this also requires `Authentication:ExternalApplicationClaim`. |

The first time hosted federation is enabled, the kernel creates the authority: a P-384 key pair and a self-signed certificate that can only sign leaf certificates. The private key is stored only wrapped by the key-encryption key you provision (next section), as a kernel-internal secret kept apart from subject keys. It is never in configuration, logs, events or audit entries, and never in the clear anywhere. Several silos converge on one authority.

### Provision the key-encryption key

The authority private key, and the private key a kernel holds after it enrolled (`FederationIdentityInstalled` in the event log), are wrapped with AES-256-GCM. The wrapping key is a key-encryption key (KEK) that you supply **outside the database**, so that someone who can read the databases and the event log cannot sign with either key. The identity and certificate serial number are bound into every wrapped key as associated data, so a wrapped key cannot be moved to another identity or certificate.

Generate 32 random bytes, base64 encoded, mount the file as a secret and give the kernel its path. The value is never configured inline:

```bash
head -c 32 /dev/urandom | base64 > /run/secrets/chronicle-federation-kek
chmod 400 /run/secrets/chronicle-federation-kek
```

```json
{
  "Chronicle": {
    "Federation": {
      "Hosted": { "KeyEncryptionKeyPath": "/run/secrets/chronicle-federation-kek" }
    }
  }
}
```

Every silo of the cluster needs the same key. Hosted federation (creating the authority, redeeming, renewing) and enrollment on a peer **refuse to operate without it**. The one exception is a storage backend that keeps internal secrets outside the event store databases, which today means only Azure Key Vault; with MongoDB, SQL and HashiCorp Vault the file is required. A `Development` environment generates the file at the configured path when it is missing and logs a warning. A production kernel never does, because a key generated by the kernel is no better than one stored next to the data.

#### Rotating the key-encryption key

Put the new key at `KeyEncryptionKeyPath` and keep the old one at `PreviousKeyEncryptionKeyPath`. Keys wrapped under the old one stay readable, and everything wrapped from then on uses the new one.

With several servers, do not change them one at a time. The identity is shared, and a server that renews under the new key writes an identity that servers still on the old key cannot unwrap. Rotate in this order:

1. Mount the new key as `PreviousKeyEncryptionKeyPath` on every server, keep the current key at `KeyEncryptionKeyPath`, and restart all of them. Every server can now read keys wrapped with either key.
2. Swap the two on every server, so the new key is at `KeyEncryptionKeyPath` and the old one at `PreviousKeyEncryptionKeyPath`, and restart them.

Leave no unused enrollment code at `CodePath` while you rotate. A server that cannot unwrap the installed identity redeems an unused code and replaces the identity for the whole cluster, see [When one server had the wrong key](#when-one-server-had-the-wrong-key).

- **An enrolled peer** re-wraps its key at its next renewal, which happens at half of the certificate lifetime. Once every certificate that was installed under the old key has been renewed, the previous key can go.
- **The authority key** is stored once and cannot be re-wrapped in place, because internal secrets are write-once. The previous key therefore has to stay configured for as long as the authority exists. Replacing the KEK without replacing the authority is not possible. If the key itself is compromised, treat the authority key as compromised too and replace the authority, see [Authority lifetime](#authority-lifetime).

#### When the key-encryption key is lost

A kernel that starts with another key-encryption key cannot unwrap the private key of its installed identity. It then neither dials nor renews, and its log says that the installed federation identity cannot be unwrapped. `GetStatus()` still reports the certificate, with `Connected` as false and, when the kernel dials, the reason in `LastError`. A key file that is missing, unreadable or malformed is reported as that instead, and never replaces an identity. That includes a configured `PreviousKeyEncryptionKeyPath` whose file is not mounted: the identity may still be wrapped with that key. Mount the file. Clear the setting only when you have confirmed that no stored key is still wrapped with that key: with an unused enrollment code configured, clearing it lets the kernel replace an identity that the file would have recovered. The only exception is a `Development` environment, which generates a missing current key file and so starts with a new key.

Check the key file on every server of the cluster first. They all need the same key, and one server with a wrong key looks exactly like a lost key.

- **Restore the key if you still have it.** Put it back at `KeyEncryptionKeyPath`, or at `PreviousKeyEncryptionKeyPath` when you want to keep the new one, and restart the kernel. Nothing else is needed.
- **Enroll a peer again if the key is gone.** Create a new enrollment on the authority and redeem its code on the peer, as in [Enroll a customer](#enroll-a-customer). The new identity replaces the unreadable one, and the kernel logs a warning with the serial number and enrollment id of the old one and the enrollment id of the new one. The code the peer was enrolled with before is spent and cannot be used again. Revoke the old enrollment on the authority afterwards.
- **The authority key cannot be recovered this way.** Without the key it was wrapped with, replace the authority, see [Authority lifetime](#authority-lifetime).

##### When one server had the wrong key

The identity is shared by the cluster. If one server runs with a wrong key and gets a new, unused code, it replaces the identity for all of them, and the servers with the right key cannot unwrap the new one. Even a code the authority then refuses clears a renewal key that was pending for the unreadable identity, because that key cannot be used by this server anyway. To recover:

1. Put the right key at `KeyEncryptionKeyPath` on every server, and restart them.
2. Create a new enrollment on the authority and redeem its code on one server.
3. Revoke the two older enrollments on the authority.

### Authority lifetime

The authority certificate is valid for 10 years. A certificate the authority issues never outlives it, and once it has expired the kernel issues nothing and logs an error. Rotating the authority is not automated: it means removing the stored authority and enrolling every customer again, because every peer pins the fingerprint in its enrollment code. Plan the replacement well before the expiry, and keep the old authority running until the last peer has moved.

When `Federation:CertificatePath` is not set, the kernel also issues the listener certificate itself from its own authority and renews it at half of its lifetime. Customers trust it because the enrollment code carries the fingerprint of the authority root. Set `CertificatePath` to present a certificate from a public authority instead.

### Enroll a customer

Create an enrollment for an opaque subject, which is whatever id you use for the customer. It becomes part of the identity `spiffe://<trust-domain>/customer/<subject>/kernel/<instance>`:

In the .NET client that is `IChronicleClient.Federation.Create("acme", instance: "prod")`. Its result carries the enrollment code, which is shown only now. Hand it to the customer over a channel you trust.

The code is one string carrying the public endpoint, the SHA-256 fingerprint of the authority root and a one-time token secret. Treat it as a password. Only a hash of the token is stored, and the code is single-use and expires.

The customer redeems it on their own kernel with `IChronicleClient.Federation.Redeem(code)`, or with the `RedeemFederationEnrollment` command.

The kernel generates a key pair locally, so the private key never leaves it. It fetches the authority certificate and checks it against the fingerprint in the code before it sends anything, then sends a certificate request and the token. It verifies the server certificate chains to that root, so the connection is trusted by the code and not by the system trust store. The identity in the issued certificate comes from the enrollment, never from the request: the request is only used for its public key. The kernel records the certificate, and the key wrapped by the key-encryption key, in its system event log and takes them into use without a restart. Redeeming again while already enrolled with the same authority changes nothing. Redeeming the same code again after it replaced an unreadable identity also changes nothing.

For automated deployments, put the code in a file and set `Federation:Enrollment:CodePath`. A kernel that is not yet enrolled redeems it at startup, and so does a kernel whose installed identity [cannot be unwrapped](#when-the-key-encryption-key-is-lost), unless the file still holds the code that identity came from. Check that every server has the right key-encryption key before you put a new code there: one server with a wrong key and an unused code [replaces the identity for the whole cluster](#when-one-server-had-the-wrong-key). Do not put the code inline in configuration. The code is spent once redeemed, so after a successful redemption the kernel deletes the file when its process can. If it cannot, it logs a warning without the file path content and you remove the file yourself.

If the response is lost after the authority records the redemption, the kernel can retry with the same pending key while that redemption can still be retried. The pending key is cluster-wide once every silo is upgraded; during a rolling upgrade an old silo may still stage a key per attempt. If the log owner does not recognize the pending-key events, the staging is kept only on the silo making the attempt.

Clearing a pending key stops it being reused; it does not delete the wrapped key from the system event log. Like the installed identity key, the wrapped pending key remains in the log.

Redeeming a code makes the kernel connect to the endpoint in the code, so the kernel treats the endpoint as untrusted input. It must be `https`. It may not resolve to a loopback, link-local (including the `169.254.169.254` cloud metadata address), unspecified, multicast or unique-local address, and it is connected to at the address that was checked, so a name cannot resolve somewhere else a moment later. There are no redirects and no proxy. Every way the authority can be unreachable, wrong or refusing produces the same answer after the same time, so the kernel does not tell what an address can reach. Settings under `Federation:Enrollment`:

| Setting | Default | Meaning |
| --- | --- | --- |
| `AllowedHosts` | empty | When set, the kernel only enrolls with and dials these hosts. Listing a host does not lift the address check: outside a `Development` environment, a host that resolves to a private or other internal-only address also needs `AllowRestrictedAddresses`. |
| `AllowRestrictedAddresses` | `false` | Allow enrollment and dialing to connect to the internal-only addresses above. A `Development` environment allows it regardless. |
| `FailureDuration` | 10 seconds | How long every failed attempt to reach the authority takes. |

To see where things stand, use `client.Federation.GetEnrollments()` and `GetIssuedCertificates()` on the authority, and `GetStatus()` on an enrolled kernel. To cut a customer off, call `client.Federation.Revoke(enrollmentId)`. It revokes the enrollment and every certificate issued from it, and takes effect at once. Creating, revoking and listing enrollments and certificates needs the `chronicle.federation.manage` capability, which administrators hold and an operator application can be given (see [Let an operator application manage hosted federation](#let-an-operator-application-manage-hosted-federation)).

`GetStatus()` returns a `FederationEnrollmentStatus`. Besides the certificate (`Enrolled`, `Identity`, `Serial`, `NotAfter`, `RenewAfter`, `Endpoint`, `AuthorityFingerprint`, `Expired`) it reports the session the kernel dialed to the authority, so an application can prove that the link is established and has worked, not only that a certificate is held:

| Member | Type | Meaning |
| --- | --- | --- |
| `Connected` | `bool` | Becomes true after a successful exchange. If the authority refuses one direction, it stays true while the other direction still works. It is false when not enrolled, when the certificate has expired, before the first successful exchange, and after the session is lost or fails. |
| `LastExchange` | `DateTimeOffset?` | When the authority last answered a pull of this kernel, when a batch from this kernel's outbox was last delivered to the authority, or when a certificate renewal last succeeded, whichever is latest. Null when none has happened since the kernel started. It is kept when the connection is lost. |
| `LastError` | `string` | The last failure of the session, scrubbed so it never holds a secret. A successful exchange clears it only if neither direction remains denied. Empty when there is none. |
| `Denied` | `bool` | The authority refused at least one direction (pull or serve) of this kernel's link, and that direction has not had a successful exchange since. |

The state is held in memory on the kernel and starts empty at each start, so a freshly started kernel is not connected until its first exchange succeeds. A kernel that does not dial reports `Connected` as false.

Redeeming a code and reading the enrollment status of a kernel are decided by their own capability, `chronicle.federation.enroll` (a kernel-scope capability, see [decision 0024](https://github.com/Cratis/Chronicle/blob/main/decisions/0024-kernel-authorization-decision-point.md)), which the administrator role includes. Store grants are scoped to a store and exclude the System store, and administrators are users, not applications, so by default only an administrator can redeem a code, or you drive it from configuration with `Federation:Enrollment:CodePath`.

To let a product redeem a code with its own client credential, list its client id in `Federation:Enrollment:Applications`:

```json
{
  "Chronicle": {
    "Federation": {
      "Enrollment": {
        "Applications": [ "billing-app" ]
      }
    }
  }
}
```

An application on the list is granted this one capability and nothing else. It can redeem a code, read the enrollment status and tell the kernel which event store its dial feeds (only for the event store and namespace the dial is bound to, see [Telling a kernel to dial at runtime](#telling-a-kernel-to-dial-at-runtime)), but it cannot create or revoke enrollments, list issued certificates, or do anything else an administrator can. The list is the only way to grant it: nothing else can make an application hold the capability, and the default (an empty list) changes nothing. The check reads the validated token and this configuration only, so it is the same over gRPC, HTTP and in-process calls, and a change to the list takes effect when the kernel is restarted. With an external authority, the application's token must also carry the claim configured in `Authentication:ExternalApplicationClaim` (see [Applications with an external authority](authentication.md#applications-with-an-external-authority)); without it the list grants nothing.

### Let an operator application manage hosted federation

Creating, listing and revoking enrollments, listing issued certificates, and setting and reading subject policies and links are decided by one kernel-scope capability, `chronicle.federation.manage`, which the administrator role includes. A platform that hands out enrollment codes to its customers, such as an operator console, does that with its own client credential, so list its client id in `Federation:Hosted:Applications` on the authority kernel:

```json
{
  "Chronicle": {
    "Federation": {
      "Hosted": {
        "Applications": [ "operator-console" ]
      }
    }
  }
}
```

An application on the list is granted this one capability and nothing else. It cannot redeem a code (that is `Federation:Enrollment:Applications`), manage pinned grants and bindings, administer users or operate event stores. The default (an empty list) changes nothing. As with the enrollment list, the check reads the validated token and this configuration only: with Chronicle's own authority the client id is the application's name, with an external authority it is the `client_id` or `azp` claim of a token that also carries `Authentication:ExternalApplicationClaim`. A change to the list takes effect when the kernel is restarted.

These operations are enforced for every caller: a caller that is neither an administrator nor on the list is refused, whether or not `EnforceAdministratorPolicyForOperations` is set.

### Renewal

A certificate lasts 14 days by default. After half of its lifetime the kernel renews it over mutual TLS with a new key, and the response can carry an updated endpoint, so the authority can move without re-enrolling customers. The kernel only follows an `https` endpoint, and the new endpoint still has to present a certificate that chains to the pinned authority and names that host, so a moved endpoint cannot be used to reach anything else. A renewed certificate must carry the same identity as the one it replaces, and is refused before it is stored if it does not. The authority renews a certificate only for as long as it would admit it: not when the enrollment it descends from was revoked, not when the subject's policy was revoked, and not when a newer instance of the subject has been enrolled since, so an earlier instance cannot renew its way back to the subject's link. A kernel that stopped renewing and let its certificate expire is refused and has to be enrolled again. `Federation:Enrollment:RenewalCheckInterval` (default 1 hour) controls how often the kernel checks.

### The public enrollment routes

The enrollment routes are on the same host and port as the federation service. Two of them do not require a client certificate, because that is how a peer without one gets one: `GET /federation/enrollment/authority`, which returns the public authority certificate, and `POST /federation/enrollment/redeem`. `POST /federation/enrollment/renew` requires the certificate to renew. The listener accepts a connection without a certificate and enforces the requirement per route, so the federation service itself still requires one.

The unauthenticated surface is kept small: a request body of at most 8 KiB, a rate limit per source address (IPv6 sources are grouped by their /64, fetching the authority and redeeming share one budget, renewing has another, and a full table of sources drops the oldest instead of refusing everyone), a cap on how many of these requests are served at once, a constant-time token comparison, and one generic refusal for an unknown, expired, used or revoked enrollment. A renewal is accepted only for a certificate this kernel issued and has not revoked, so a leaked authority key alone cannot mint a working identity.

### Policy per subject

A certificate says who a peer is. A policy says what that peer may do. The policy is keyed by the opaque subject in the identity, so a subject with many links, for example one per product environment, has one policy. Set it on the authority kernel with these commands (administrators, and applications listed in `Federation:Hosted:Applications`):

| Command | Effect |
| --- | --- |
| `SetFederationPolicy(Subject, Direction, EventStore, Namespace, AllPublic, EventTypes)` | Creates the policy of a subject, or changes what it may do in one direction. |
| `SuspendFederationPolicy(Subject)` | Refuses the subject's links until it is resumed. |
| `ResumeFederationPolicy(Subject)` | Admits a suspended subject again. |
| `RevokeFederationPolicyDirection(Subject, Direction)` | Refuses one direction of the subject's links at once and leaves the other running. Set the direction again to allow it again. |
| `RevokeFederationPolicy(Subject)` | Refuses the subject's links for good. A revoked subject cannot be set again; enroll a new subject instead. |

`AllPolicies` lists them. Every change is an event with the identity that acted, and takes effect on the subject's links at once without affecting any other subject.

Each direction has its own entry, seen from the kernel that accepts the connection: `AcceptorOutbound` means the peer pulls events from this kernel, `AcceptorInbound` means the peer sends events to it. An entry names the target (an event store and a namespace) and the allowed event types, either every public event type or a list. The ceiling is always the public event types. Event types with protected values are forwarded only where [Personal data across a link](#personal-data-across-a-link) allows it. For `AcceptorInbound`, the peer opens the connection and serves its events over it, as described in [One connection for both directions](#one-connection-for-both-directions).

A peer is admitted only when all of these hold, and every check reads the current state:

1. The client certificate chains to this kernel's authority and is within its validity.
2. The identity in its subject alternative name is exactly `spiffe://<trust-domain>/customer/<subject>/kernel/<instance>` in this kernel's trust domain.
3. Its serial number is in the registry of certificates this kernel issued, was not revoked, and was issued for that same identity. A certificate that chains but was never issued here, for example one signed with a leaked authority key, is refused.
4. The subject has a policy and it is active, not suspended or revoked.

The target comes from the policy alone, never from the certificate or the request. A pull request may leave the event store and namespace empty or name the policy's target, and anything else is refused, so one subject can never address another subject's target. Every refusal gives the peer the same empty, denied answer, so nothing about what exists can be learned; the reason is only logged on this kernel.

Pinned grants and bindings are unaffected. A client certificate that matches a pinned grant is served by that grant only and is never widened by a policy. A certificate with no pinned grant is the only one considered for hosted admission.

### Manage policies from the .NET client

An operator application can manage the policy of every subject through the client alone, without reaching into the generated contracts. `IChronicleClient.FederationPolicies` returns an `IFederationPolicies` (namespace `Cratis.Chronicle.Federation`) for the kernel the client is connected to. Every member needs the `chronicle.federation.manage` capability on that kernel, the same as the commands above, and a command the kernel refuses throws, so a policy that was not changed is never reported as changed.

| Member | Effect |
| --- | --- |
| `Set(subject, entry)` | Creates the policy of a subject, or changes what it may do in one direction. The `FederationPolicyEntry` carries the `FederationDirection`, the target event store and namespace, `AllPublic` and the allowed event types. |
| `Suspend(subject)` | Refuses the subject's links until it is resumed. |
| `Resume(subject)` | Admits a suspended subject again. |
| `RevokeDirection(subject, direction)` | Refuses one direction at once and leaves the other running. |
| `Revoke(subject)` | Refuses the subject's links for good. |
| `GetPolicies()` | Returns a `FederationPolicyInformation` per subject: its status, its entries and who changed it last. |
| `GetLinks()`, `GetLink(subject)` | Return the live link state described below. `GetLink` returns null for a subject that has no policy. |

`FederationDirection` has the same two values as the contract, `AcceptorOutbound` and `AcceptorInbound`, and keeps the meaning described above.

#### Link status

A `FederationLinkInformation` answers whether a subject is connected and what has moved. `Connected` says whether the subject's dialer has a session open now. `LastActivity` is when events last moved in either direction. `Outbound` and `Inbound` are a `FederationLinkTraffic` each, with the time of the last activity, the number of events and the number of content bytes in that direction. `Throttled` counts the outbound pulls that were throttled. `InboundState` is the state of the inbound direction, such as `Streaming`, `Idle` or `Backoff`, and `LastError` is its last error, empty when there is none.

Lag is only known where this kernel appends to its own inbox, so `Inbound.Lag` is the number of events the dialer has that are not yet received, and `Outbound.Lag` is always null. The link state is operational: each kernel node keeps it in memory, so it starts empty when a node restarts and shows what the node that answered has seen. Do not use it as an audit trail; the policy changes are the audit trail.

### One connection for both directions

A kernel behind a firewall dials out, and one connection carries events both ways. The existing `Pull` call is unchanged. The dialer opens a second call, `Serve`, on the same HTTP/2 connection: the accepting kernel sends pull requests as frames, and the dialer answers each with a batch read from its own outbox. The accepting kernel appends what arrives to the inbox its policy names, with the same guarantees as a pull link:

- Delivery is at least once, duplicates are dropped per origin, and an event whose origin is the accepting kernel's own store is rejected so two stores that serve each other cannot loop.
- The cursor is the tail of the inbox that was appended to, so a reconnect through any silo resumes from the last event that really arrived. The session is owned by a grain keyed by the subject; a newer connection supersedes an older one.
- Backpressure is the request/answer rhythm itself: the dialer is only asked for the next page when the previous one was appended. The per-link rate limits apply to each direction on its own.
- Each direction is decided by its own policy entry, read again before every request. From the accepting kernel's point of view, what the dialer produces is the `AcceptorInbound` entry and what the dialer consumes is the `AcceptorOutbound` entry. Revoking one with `RevokeFederationPolicyDirection` ends that direction while the other keeps running on the same connection; revoking the certificate or the subject ends both.

The dialer reconnects with backoff when the connection is lost and resumes both directions from their cursors. When it renews its certificate it reconnects once so the new certificate is presented.

#### Dial-only mode

`Federation:Enabled` starts both the listener and the consumer, as it always did. To run only the dialer, leave it off and configure `Federation:Dial` instead. The kernel then opens no listener, needs no listener certificate and no open port. It presents the certificate it obtained by [enrolling](#enroll-a-customer), trusts the authority root that came with the enrollment rather than the system trust store, and keeps its connection up through renewals.

```json
{
  "Chronicle": {
    "Federation": {
      "Enrollment": { "CodePath": "/run/secrets/chronicle-enrollment-code" },
      "Dial": {
        "Enabled": true,
        "EventStore": "customer",
        "Namespace": "Default",
        "LogicalSource": "hosted",
        "Serve": true,
        "ServeEventTypes": []
      }
    }
  }
}
```

| Setting | Meaning |
| --- | --- |
| `Enabled` | Dials the authority this kernel enrolled with. Off by default. |
| `EventStore`, `Namespace` | The local event store whose inbox receives the authority's events and whose outbox is served to it. `EventStore` has no default and is required for dialing; `Namespace` defaults to `Default`. |
| `LogicalSource` | The source name your event store subscriptions use for the authority. Defaults to `hosted`. |
| `Serve` | Also produces this kernel's public outbox to the authority over the same connection. Off by default; the authority still needs an `AcceptorInbound` entry for this kernel. |
| `ServeEventTypes` | Limits what is served. Empty serves every public event type, except types with protected values, which are never served over a dialed connection. |

Because the authority decides the target from the policy, the dialer names no event store or namespace on the authority.

#### Telling a kernel to dial at runtime

A kernel that was enrolled by redeeming a code needs no `Federation:Dial` configuration. Tell it which event store the link feeds with `IChronicleClient.Federation.ConfigureDial(eventStore, logicalSource)`, or with the `ConfigureFederationDial` command. The kernel starts dialing without a restart, remembers the settings across restarts, and ignores repeated requests with the same settings. Configuration that enables dialing wins over the runtime settings. An application that redeems a code for its own kernel, such as the Direct connection page of a product, calls it right after the redemption so the first exchange happens as soon as the code is accepted.

The dial is bound to one event store and namespace. The first runtime request binds them unless configuration enables dialing through `Federation:Dial`. An application listed in `Federation:Enrollment:Applications` can resend the same event store and namespace to adjust the logical source and serving. The event store name is case-sensitive. The namespace is matched without regard to case, and an update keeps the spelling already bound.

Only a caller with administrator privileges can move a runtime binding. Passing the `AdministratorOperations` policy in audit mode does not grant this privilege. An enrollment application cannot tell a kernel to dial before it is enrolled. The System event store is rejected both at runtime and at startup if configured as the target of an enabled dial.

The first request is trusted: an enrollment application can choose the event store and namespace once. To remove that choice, pin them with `Federation:Dial` (`Enabled`, `EventStore`, `Namespace`) before the application calls the kernel. Configuration takes precedence over runtime requests, so the application can only confirm it.

The .NET client defaults `serve` to `true` when you call `ConfigureDial`. To dial without serving the local outbox, pass `serve: false`, or set `Serve` to `false` when sending `ConfigureFederationDial` directly. The kernel uses the command's `Serve` value as sent: an omitted gRPC `Serve` field is `false`. With `Federation:Dial` configuration, serving is also off unless you set `Serve` to `true`.

### Audit trail

Every step is an event in the system event log: `FederationAuthorityCreated`, `FederationEnrollmentCreated`, `FederationEnrollmentRevoked`, `FederationCertificateIssued` (subject, serial number, expiry, why, and who acted) and `FederationCertificateRevoked`, `FederationPolicySet`, `FederationPolicySuspended`, `FederationPolicyResumed`, `FederationPolicyDirectionRevoked` and `FederationPolicyRevoked` for the policies, and on an enrolled kernel `FederationIdentityInstalled`. The `FederationCertificateIssued` events are the registry of every certificate the authority issued. Events never contain the token secret, the enrollment code or a private key. The private key of an enrolled kernel is recorded only wrapped by the key-encryption key you provision, bound to its identity and serial number.

## Rotating a certificate

Pins are of the public key. Add a grant with the pin of the new key, switch the peer to the new certificate, then revoke the old link. For a server certificate, deploy the new certificate on the producer, update the binding's `ServerPin`, then retire the old one.
