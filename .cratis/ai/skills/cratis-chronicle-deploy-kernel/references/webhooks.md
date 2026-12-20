<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/webhooks.md -->
# Webhook and external service delivery

## Contents

- Destination policy
- Delivery, retry and quarantine
- Recovery probe
- Managed identity
- Verify delivery after registering a webhook

The kernel calls out to webhook receivers and external services. These
settings decide where it may call and how it behaves when a call fails. The
environment form is `Cratis__Chronicle__Webhooks__<Setting>`.

## Destination policy

`webhooks.validation` and `externalServices.validation` take the same values:

| Mode | Behaviour | Use when |
| --- | --- | --- |
| `Warn` | Logs policy violations and still delivers, except to cloud metadata addresses. Default of a development image | Local development only |
| `BlockLocalAddresses` | Blocks loopback and local destinations, warns about other violations. Default of a production image | The baseline for shared environments |
| `BlockPrivateAddresses` | Also blocks private and special-purpose address ranges | Receivers are always on public addresses |
| `Enforce` | Rejects every target that violates policy | Destinations are fully known and listed |

| Setting | Default | Meaning |
| --- | --- | --- |
| `webhooks.allowedHosts` | empty | Hosts the kernel may call: exact names or wildcard subdomains such as `*.example.com` |
| `webhooks.eventStoreAllowedHosts.<store>` | empty | Hosts for one event store. An entry replaces the global list for that store; it does not extend it |
| `webhooks.allowInsecureHttp` | `false` | Permit `http://` targets on a development image. A production image ignores it |

`externalServices` has the same `validation`, `allowedHosts`,
`eventStoreAllowedHosts` and `allowInsecureHttp` settings. Set the mode
explicitly per deployment instead of relying on the image default, and
investigate a blocked target rather than loosening validation to reach it.
OAuth token endpoints a webhook uses are destinations too.

## Delivery, retry and quarantine

| Setting | Default | Meaning |
| --- | --- | --- |
| `webhooks.requestTimeoutSeconds` | 60 | Time allowed for one delivery |
| `webhooks.testTimeoutSeconds` | 10 | Time allowed for a test call from the Workbench |
| `webhooks.retryDelaySeconds` | 2 | Base of the growing wait between retries of one delivery |
| `webhooks.circuitBreakerSamplingDurationSeconds` | 30 | Window used to decide a receiver is failing |
| `webhooks.circuitBreakerBreakDurationSeconds` | 15 | How long calls to a failing receiver are paused |
| `webhooks.maximumRetryAfterSeconds` | 86400 | Longest `Retry-After` the kernel honours from a receiver; longer values are clamped |

Webhook observers have their own failed-partition policy under
`webhooks.retry`, separate from `observers`:

| Setting | Default | Meaning |
| --- | --- | --- |
| `webhooks.retry.maxRetryAttempts` | 0 | Unlimited attempts within the retry budget |
| `webhooks.retry.maximumBackoffDelay` | 3600 | Longest wait between attempts, in seconds |
| `webhooks.retry.retryBudget` | 24 hours | How long a failing partition keeps retrying |
| `webhooks.retry.quarantineOnFailedPartitionCount` | 5 | Quarantine the webhook once this many partitions fail |
| `webhooks.retry.quarantineOnFailedPartitionPercentage` | 0.5 | Or once half of its partitions fail |

A receiver outage therefore does not lose events: deliveries wait, retry, and
the webhook is quarantined if the outage is broad.

## Recovery probe

A quarantined webhook is probed automatically under `webhooks.probe`:

| Setting | Default | Meaning |
| --- | --- | --- |
| `enabled` | `true` | Probe quarantined webhooks |
| `initialDelaySeconds` | 60 | Wait before the first probe |
| `backoffFactor` | 2 | Growth of the wait between probes |
| `maximumDelaySeconds` | 3600 | Longest wait between probes |
| `jitterRatio` | 0.2 | Random spread on each wait |
| `timeoutSeconds` | 30 | Time allowed for one probe |

A probe is a real delivery of a pending event, not an empty health request.
When it succeeds the quarantine ends and delivery resumes. Its schedule is
independent of the retry budget.

## Managed identity

A webhook can authenticate with the kernel's cloud managed identity instead of
a stored secret. Nothing is allowed until listed under
`webhooks.managedIdentity`:

| Setting | Default | Meaning |
| --- | --- | --- |
| `allowedScopes` | empty | Token scopes a webhook may request |
| `allowedClientIds` | empty | User-assigned identities a webhook may use |
| `allowSystemAssigned` | `false` | Permit the system-assigned identity |

List the narrowest scopes; a webhook definition can otherwise obtain tokens for
anything the kernel's identity can reach.

## Verify delivery after registering a webhook

Registration is not a test of the receiver. Validate the receiver URL and any
OAuth authority before authorizing outbound traffic. Test with one disposable
event and a receiver that records the event identity atomically with its
effect. Check the receiver's receipt as well as observer progress. If
registration succeeded but no receipt exists, inspect the failed partition,
the receiver's response and the quarantine state before prescribing another
send.
