---
title: Cratis Chronicle namespace incarnation fence
description: Fence named-namespace appends to a captured lifetime, handle stable errors, and understand recovery, retries, and phase-1 limits.
---

A Cratis Chronicle namespace name can be removed and reused. A decision made for the old namespace must not become a write to the replacement merely because the name is the same. The namespace incarnation fence lets a writer capture a kernel-issued identity **before its decision reads** and require that identity at commit.

Writers opt into the lifetime binding for named application namespaces. The binding is not a namespace authorization token, a read-set concurrency check, or a guarantee that every old client and administrative write path is fenced.

For a working client pattern, see [Bind a .NET writer to a namespace incarnation](../clients/dotnet/namespace-incarnation-binding.md). For interrupted removal, see [Recover a namespace removal](../operations/recover-a-namespace.md).

## Upgrade before removing namespaces

On storage that keeps namespace lifecycles, coordination is on by default. Ensuring a name opens and records its incarnation.

**Do not remove namespaces during a rolling upgrade.** Wait until every silo and namespace administration endpoint runs the upgraded code. Older silos can ignore the lifecycle and write to the name while a newer silo is removing it. Rolling back to code that ignores the lifecycle also loses this protection.

For incarnation-bound appends and snapshot fencing, enable `ChronicleOptions.Features.NamespaceIncarnations` consistently after upgrading. A fenced snapshot can adopt a durably listed first incarnation without sending another creation notification, but it cannot recreate a removed namespace. Protected appends also require a compatible storage provider. MongoDB requires a transaction-capable replica set or mongos; a standalone server is refused. SQL uses a transaction containing the namespace marker fence and event/receipt work. A missing provider capability or uninitialized marker is a refusal, not permission to use an unfenced write.

Namespace authorization remains separate:

| Operation | Required event-store capability |
| --- | --- |
| Look up an incarnation binding | Read: `chronicle.event-store.read` |
| Append through a bound writer | Append: `chronicle.event-store.append` |
| Inspect removal status, resume, or abort | Manage: `chronicle.event-store.manage` |

Read, Append, and Manage are independent grants. A grant for another event store does not cover the target store. **Configure store entitlement enforcement before exposing the operator APIs**: `authentication.enforceStoreEntitlements` is audit-only when `false`; the namespace feature does not enable authorization enforcement. See [Authentication configuration](../hosting/configuration/authentication.md).

## Capture the lifetime before deciding

An authorized binding lookup returns the canonical namespace name, lifecycle status, protocol version, and an incarnation identity only when the namespace is Open. Lookup does not Ensure, create, or reopen a namespace. An absent lifecycle rejects the lookup with `NamespaceIncarnationUnavailable` plus the detail code `NamespaceLifecycleNotFound`, so you can tell an absent namespace from a kernel that cannot fence.

The non-open states are Preparing, Closing, Removed, and RecoveryRequired. None admits a bound writer. Do not generate an identity locally or treat a namespace spelling, creation timestamp, or cached event-store instance as an incarnation.

Capture and enroll the binding before reading the state used to decide an append. Keep that binding through single events, batches, named tags, idempotency keys, effect receipts, and unit-of-work commit. Looking up a binding alone does not enroll existing writers or units of work.

The provider checks the supplied incarnation before event or receipt work in the same transaction. This prevents a stale writer from succeeding merely because an idempotency key already has a receipt. It does not replace the append's normal concurrency scopes, constraints, or authorization checks.

If the namespace closes or is replaced after the reads, the old decision must fail closed. Do not refresh the binding and replay that decision into the replacement. A new lifetime requires a new, intentional operation with new decision reads.

## Stable failure codes

Recognized typed namespace failures are normalized to the following literal codes in Core/gRPC result-envelope `ExceptionMessages`. Check the envelope's authorization, validation, exception, and success fields; a transport response is not itself a successful operation. Unrelated failures are not converted into namespace failures by matching their messages or type names.

| Code | Meaning | Client or operator response |
| --- | --- | --- |
| `NamespaceClosing` | Removal has closed admission. | Stop issuing new decisions for this lifetime. Inspect removal status; do not recreate the namespace as a retry. |
| `NamespaceInitializing` | Initialization has not admitted the operation. | Wait with a bounded policy for initialization to complete before starting a fresh decision. Do not manufacture a binding. |
| `NamespaceRecoveryRequired` | Automatic lifecycle progress cannot safely continue. | Treat as terminal for automatic retries. Stop tenant work and use the authorized recovery workflow. |
| `NamespaceIncarnationMismatch` | The installed marker belongs to another lifetime. | Discard the old decision. Only explicit application intent may start a fresh operation against a newly captured binding. |
| `NamespaceIncarnationClosed` | The expected lifetime's marker is closed. | Do not replay the old decision or switch its identity. Inspect the lifecycle before deciding what new work is valid. |
| `NamespaceIncarnationUnavailable` | No admissible identity/provider capability is available, coordination is disabled, or the namespace has no lifecycle. Always the first entry, followed by one of the two detail codes below. | Read the detail code. Never fall back to an unfenced append. |
| `NamespaceLifecycleNotFound` | Detail of `NamespaceIncarnationUnavailable`: the namespace is absent or never had a lifecycle. | Ensure the namespace through an intentional operation, or treat it as already gone. A pinned removal of an absent namespace fails with this code. A kernel that sends only the generic code, with no detail code, is older: treat it as unfenced and fail closed. |
| `NamespaceIncarnationFencingUnavailable` | Detail of `NamespaceIncarnationUnavailable`: coordination is disabled or the provider keeps no lifecycles or transactions. | Check feature rollout and provider support. The kernel cannot fence anything yet. |
| `NamespaceIncarnationRequiresReactivation` | The server activation was loaded for a different lifetime. | Server-side reactivation/reconciliation is needed. Keep the supplied binding unchanged; repeatedly acquiring a client writer is not a substitute. |
| `NamespaceWriteConflict` | A conditional lifecycle write or operator operation/revision precondition lost. | Re-read status and re-evaluate the action. Do not blindly substitute a newer revision or operation id. |
| `NamespaceRemovalCannotBeAborted` | Aborting would risk destructive or unresolved work. | Leave admission closed. Investigate the prior outcome; do not force the old identity open. |
| `NamespaceRemovalOutcomeUnverified` | Storage does not show the expected outcome of an outstanding Drop or DeleteListing, or the issuing node still tracks the outstanding Cleanup or Drop as running. | Leave admission closed and investigate the prior operation; do not reissue it. |
| `NamespaceRemovalNotReconcilable` | The removal has no outstanding Cleanup, Drop, or DeleteListing in RecoveryRequired. | Re-read status and follow the [namespace removal recovery workflow](../operations/recover-a-namespace.md). |

A lookup's non-open status is also a refusal to enroll; not every such snapshot is returned as an exception code. The .NET client additionally uses `NamespaceBindingsNotSupported` for missing/unsupported binding support and `NamespaceBindingNotValid` for invalid enrollment. See the [client guide](../clients/dotnet/namespace-incarnation-binding.md#handle-refusals).

`NamespaceRecoveryRequired` stops the .NET client's automatic namespace-registration retry loop. Do not wrap that terminal result in an application policy that retries indefinitely.

**HTTP behavior is unchanged.** Phase 1 adds no namespace-specific HTTP status mapping, including no new promise of 409 or 503 responses. Existing HTTP result handling and exception-detail redaction still apply. The stable-code contract above is for Core/gRPC envelopes; do not bypass HTTP redaction or infer a namespace state from HTTP status alone.

Treat `NamespaceIncarnationUnavailable` without a detail code as unfenced and fail closed: an older kernel sends only the generic code, and you cannot tell from it whether the namespace is absent.

## Remove a pinned incarnation

Removal can also be pinned to the incarnation you captured, so a removal decided for one lifetime cannot delete its replacement. Pinned removal is its own operation: the `RemoveNamespaceIncarnation` rpc on the Namespaces service, whose request carries the event store, the namespace, and a **required** incarnation. `RemoveNamespace` is unchanged and takes no incarnation.

A kernel that predates pinned removal answers the new rpc with gRPC `UNIMPLEMENTED`. Treat that as "pinned removal is not supported" and fail closed: never fall back to `RemoveNamespace`, which would remove whatever incarnation is current. The .NET client maps `UNIMPLEMENTED` to `NamespaceBindingsNotSupported`. The `namespace-removal-incarnations` capability is advertised for discovery only; correctness does not depend on checking it first.

The kernel compares the expected incarnation in the namespace owner's turn, before it closes admission or resumes a closing removal:

| Current lifecycle | Result |
| --- | --- |
| Same incarnation, open or closing | Removal starts or resumes. |
| Same incarnation, already Removed | Success; nothing is written. Removal is idempotent for that incarnation. |
| A different incarnation | `NamespaceIncarnationMismatch`; nothing changes, including a removal already closing for the other incarnation. |
| No lifecycle and no listed namespace | `NamespaceIncarnationUnavailable` with `NamespaceLifecycleNotFound`. |
| A listed namespace that predates lifecycles | `NamespaceIncarnationMismatch`; no caller can hold an incarnation for it. |
| Storage keeps no lifecycles | `NamespaceIncarnationUnavailable` with `NamespaceIncarnationFencingUnavailable`; the removal is not attempted unpinned. |

An empty incarnation (all zero) fails validation.

## Retries and deadlines

Protected storage transactions share one budget of **three total attempts**, including the initial transaction and receipt-collision recovery. Only definite aborted transaction conflicts are retried. An allowed retry waits **25–100 ms** of cancellable jitter; the first attempt is not delayed. Collision resolution does not receive a new budget or namespace identity.

A storage caller may supply the absolute `NamespaceCommitContext.Deadline`. It is linked to activation cancellation, checked around backoff and transaction/commit boundaries, and never renewed by a retry. Without an explicit deadline, the existing activation token remains in effect. This phase does not invent a new default timeout, add a high-level .NET append deadline argument, or automatically propagate an HTTP/gRPC deadline into that storage context.

Cancellation or deadline expiry before commit submission refuses the uncommitted work. After submission, loss of the acknowledgement remains an **unknown commit outcome**: it is not a definite abort and must not trigger an automatic transaction retry. Conversely, an actual commit acknowledgement remains a known success even if it arrives after the deadline. A timeout alone is not proof that nothing committed.

Namespace removal has a separate persisted recovery budget: at most **five automatic attempts per budget**, a **30-second whole-attempt observation window**, and a **one-minute retry delay** for eligible failures. The observation window does not restart at every checkpoint. A held Cleanup extends the deadline by 60 seconds when the current window expires and observer cleanup has made progress since the last check. Activation changes do not reset the consumed budget. A timeout does not cancel the underlying provider effect. A later attempt can repeat a checkpoint that is safe to run again for the same incarnation. If an effect cannot be repeated safely, or the retry budget runs out, the lifecycle moves to RecoveryRequired. An authorized resume can grant a fresh budget only when its safety preconditions hold.

## Phase-1 boundaries

- The client binding/writer and unit-of-work opt-in described here is available in the .NET client. Do not infer equivalent opt-in helpers in other clients from the shared wire contracts.
- Ordinary cached writers and legacy interfaces remain available. They do not acquire this decision-to-lifetime binding merely because a lookup occurred, and must not be an automatic fallback from a protected operation.
- The guarantee is for the supported named-namespace append/receipt paths. It does not extend to imports, bulk/administrative mutation paths, default/System-store administration, or arbitrary custom providers.
- The fence is not read-set isolation or a promise of complete physical erasure. Provider cleanup is provider-specific; application-owned read models and any retained data require separate handling. A Removed lifecycle is not evidence that all external data was deleted.
- Resume is not a force-recovery API. There is no phase-1 option to clear an unknown destructive outcome or reopen a retired identity based only on backend health or elapsed time.
- New Core/gRPC errors do not change HTTP status/redaction rules or establish automatic RPC-deadline propagation.
