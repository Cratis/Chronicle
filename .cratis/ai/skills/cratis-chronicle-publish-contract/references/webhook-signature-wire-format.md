<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/webhook-signature-wire-format.md -->
# Webhook signature wire format

Use this when the receiver of a signed webhook is not a .NET process, so it must verify deliveries itself. A .NET receiver uses the client's `WebhookSignatureVerifier` instead (C# integrations, `references/csharp-integrations.md`), which covers the signed message and the steps under [Verify a delivery](#verify-a-delivery). A .NET receiver still loads and refreshes the keys, answers the request and handles repeats itself. The verifier keeps the keys it was created with, so create a new one from every refreshed key set.

## Contents

- [What a signed request carries](#what-a-signed-request-carries)
- [The signed message](#the-signed-message)
- [Get the public keys](#get-the-public-keys)
- [Verify a delivery](#verify-a-delivery)
- [Key rotation](#key-rotation)
- [Repeats and replays](#repeats-and-replays)
- [Anti-patterns](#anti-patterns)

## What a signed request carries

The kernel generates these headers only for a webhook registered with Ed25519 signing, and there it replaces any custom header of the same name. An unsigned webhook gets none from the kernel, but its custom headers may use these names, so their presence alone proves nothing.

| Header | Contents |
| --- | --- |
| `webhook-id` | Identifier of the delivery. It stays the same when the kernel retries the same delivery. Treat it as opaque. |
| `webhook-timestamp` | Time of signing in Unix seconds, as decimal digits. |
| `webhook-signature` | One or more signatures separated by a space, each written `v1a,<base64>`. |
| `Cratis-Key-Id` | Id of a signing key. A hint for noticing an unknown key; never base the accept or reject decision on it. |

The framing follows Standard Webhooks with its asymmetric `v1a` signature version.

## The signed message

- Message bytes: the UTF-8 bytes of `<webhook-id>.<webhook-timestamp>.` followed by the request body exactly as received. The header values are used as sent, joined by dots.
- Algorithm: Ed25519 (RFC 8032). Each signature is 64 bytes, Base64-encoded after the `v1a,` prefix.
- The body is JSON, but the signature covers its bytes. Read the raw body before any JSON parser touches it; a body that was parsed and serialized again fails verification as soon as one byte differs.

## Get the public keys

The keys belong to the **event store**, not to one webhook: every signed webhook of a store is verified with the same keys.

- Each public key is the text `whpk_` followed by the Base64 of the 32-byte Ed25519 public key. Remove the prefix and Base64-decode to get the key.
- Read them from the kernel with the `GetWebhookSigningKeys` operation of the `Webhooks` gRPC service, passing the event store name. Each entry has `KeyId`, `Algorithm`, `PublicKey`, `Status` (`Active` or `Overlap`), `CreatedAt` and `OverlapEndsAt`. Private keys are never returned.
- A receiver that cannot reach the kernel gets the keys as configuration from an operator who can: each `whpk_...` string with its status and `OverlapEndsAt`. A bare key string carries no expiry, so the receiver would trust it indefinitely. The operator supplies the complete updated set at every rotation, before the overlap ends.
- Load the keys when the receiver starts and keep them in memory. The kernel does not push keys to receivers, so the receiver replaces its set on its own schedule, as described under [Key rotation](#key-rotation).

## Verify a delivery

1. Reject the request when `webhook-id`, `webhook-timestamp` or `webhook-signature` is missing or empty, when `webhook-id` contains a dot, or when `webhook-id` is not well-formed text that encodes to UTF-8 without loss. Never substitute a replacement character for a malformed sequence or an unpaired surrogate; reject instead.
2. Reject it when `webhook-timestamp` is not canonical decimal seconds: ASCII digits `0`-`9` only, with no sign, no spaces and no leading zeros, and a value within the signed 64-bit range (at most `9223372036854775807`). Parse it so that a longer run of digits is rejected, not wrapped or truncated. Reject it also when it is more than five minutes from the receiver's clock in either direction. Keep the clock synchronized.
3. Build the message from the two header values and the raw body, as above, encoding strictly as UTF-8.
4. Reject the request when `webhook-signature` is longer than 4096 characters. Otherwise split it on spaces and keep the entries that start with `v1a,`; ignore entries of any other version. Reject the request when no `v1a` entry is left. Base64-decode the rest of each entry and skip an entry that is not valid Base64 of exactly 64 bytes. Reject the request when no signature remains.
5. Accept the request when **any** of those signatures verifies under **any** usable key: an active key, or an overlap key whose `OverlapEndsAt` is still in the future. Otherwise reject it and do not process the body.

The kernel takes only a `2xx` answer as an acknowledgement. Choose the answer by cause:

| Situation | Answer | What the kernel does |
| --- | --- | --- |
| The request fails any of steps 1 to 5 with the receiver's keys current | `401` | Treats a final `401` as a configuration problem and pauses the whole webhook |
| The receiver cannot decide yet: it has no keys loaded, or the refresh a failed verification calls for cannot reach the key source | `503` with `Retry-After` | Defers the partition until the time given and sends again, without spending a retry or pausing the webhook |
| The request verifies and is handled, or verifies and its `webhook-id` was already handled | `2xx` | Moves on to the next batch |

When the webhook authenticates with OAuth or a managed identity, the kernel answers a `401` by refreshing its token and sending the batch once more; the answer to that second request decides, so a resend the receiver accepts does not pause the webhook. Do the failure-triggered refresh described under [Key rotation](#key-rotation) before answering `401`, not after.

## Key rotation

- The kernel signs every delivery once per usable key: the active key and every overlap key whose overlap has not ended. `webhook-signature` carries one signature for each. An earlier overlap stays open through a later rotation, so there can be more than two. A receiver holding any of those keys accepts the delivery, provided the header passes step 4; that is why step 5 tries every signature against every key. Each entry is 92 characters, so 44 signatures fit in the 4096-character limit and a header carrying more is rejected whole. Let overlaps end before rotating again, so the count stays far below that.
- A replaced key is listed with status `Overlap` and its own `OverlapEndsAt`. Stop trusting each overlap key once its own time has passed; after that it is no longer listed.
- Replace the key set proactively; do not wait for a failure. A key the receiver loaded as `Active` keeps verifying all through its overlap, so a receiver that refreshes only on failure never learns that the key was replaced or when it expires, and goes on trusting it. Read the keys again on a fixed interval well shorter than the overlap the operator allows at rotation. A receiver that cannot reach the kernel gets the same from its operator: the complete new set at every rotation, before the overlap ends.
- Replace the whole set each time, never merge into the old one: keep exactly the keys listed, with the status and `OverlapEndsAt` now listed, and drop every key that is no longer listed.
- As a fallback, when verification fails and `Cratis-Key-Id` names a key the receiver does not hold, read the keys again at once and verify once more. If it still fails, reject. Never accept a delivery because its key id is unknown.

## Repeats and replays

- The timestamp tolerance limits how long a captured request stays usable; it does not make a request single use. Record the `webhook-id` of every delivery that verified and was handled. Verify a repeat like any other request; when it verifies and its `webhook-id` is recorded, answer `2xx` without applying its effect again. Any other answer makes the kernel send it again or pause the webhook. Never answer `2xx` to, or record the id of, a request that failed verification.
- A replay of the webhook from Chronicle is a new delivery with a new `webhook-id` carrying the same events under the same sequence numbers. So `webhook-id` stops a re-sent request, while the effect itself stays keyed on the event, as described under **Webhook** in `SKILL.md`.

## Anti-patterns

- Verifying a re-serialized body, or a body a framework already decoded and re-encoded.
- Picking the key by `Cratis-Key-Id` and verifying only against it, or skipping verification when the id is unknown.
- Failing the request on a signature entry of an unknown version instead of ignoring that entry.
- Refreshing keys only when verification fails: a replaced key stays trusted after its overlap has ended.
- Answering `401` while the keys cannot be loaded, or anything but `2xx` to a verified repeat.
- Hard-coding one public key with no way to add a second: the next rotation rejects every delivery once the overlap ends.
- Treating a valid signature as authorization. Signing proves origin and integrity; keep the receiver's authentication as well.
