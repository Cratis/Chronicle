---
id: 0042-personal-data-crosses-a-federation-link-only-by-explicit-opt-in
title: Let a federation link carry personal data only when its grant or policy entry opts the event type in, released by the producer and protected again by the consumer under the same subject
status: proposed
stage: none
class: contract
reversibility: costly
proposed: 2026-12-23
applies-to:
  - Source/Kernel/Core/Federation/FederationPullService.cs
  - Source/Kernel/Core/Federation/FederationGrant.cs
  - Source/Kernel/Core/Federation/FederationPolicyEntry.cs
  - Source/Kernel/Core/Federation/FederationInbox.cs
  - Documentation/hosting/configuration/federation.md
---

<!-- markdownlint-disable-next-line MD025 -->
# Let a federation link carry personal data only when its grant or policy entry opts the event type in, released by the producer and protected again by the consumer under the same subject

Proposed on 2026-12-23 for [#7221](https://github.com/Cratis/Chronicle/issues/7221). It is accepted when the pull request that introduces it is approved. It builds on [0027](0027-secure-event-store-federation.md), which deferred cross-organization key and erasure behavior.

## Context

Decision 0027 made the producer skip every event whose type carries a protected property (`[PII]` or `[Encrypted]`). That keeps plaintext and key material inside one organization, and it also stops the contracts that exist to move a person between an operator and a product: an invitation carries the invited person's address and names, and a mail request carries a recipient address. With the safeguard none of these can run between two kernels, whatever the grants say.

## Decision

1. **Opt in per event type, on the entry that governs the link.** A grant (`FederationGrant`, configuration or runtime) and a hosted policy entry list the event types that may carry protected values (`ProtectedEventTypes`). It is empty by default. Without it a protected event type is skipped and counted as `skipped-protected`, exactly as before. Each direction has its own entry, so the operator-to-product and product-to-operator links are opted in independently. An event type that is listed must also be granted, unless the entry covers all public event types.
2. **The producer releases the values.** For an opted-in event type the producer decrypts the protected values with the key of the event's compliance subject (the event subject, or the event source id when none is set) and sends them in the clear inside the already mutually authenticated and encrypted link. Key material never crosses. The values travel only to the one peer the link addresses.
3. **The consumer protects them again for the same subject.** The event is appended to the inbox through the normal append path, which applies the consumer's compliance rules to the values under the subject carried with the event. The consumer therefore holds its own copy under its own key, in its own store, and erases it independently of the producer.
4. **The compliance subject is the same on both sides.** The subject travels with the event, so the subject a person is known by in the producer is the subject their data is stored under in the consumer. An operator who uses the same identifier for the same person in both organizations can erase them in both.
5. **Erasure is not propagated by this decision.** Erasing a subject on the producer does not erase the consumer's copy, and the reverse. Propagating a revocation to every federated store that received the subject's data is a separate piece of work, tracked in [#7222](https://github.com/Cratis/Chronicle/issues/7222). Until it exists, an operator who opts an event type in accepts that each side erases on its own.
6. **It is observable.** Events whose protected values were released are counted by `chronicle.federation.events.forwarded.protected` next to `chronicle.federation.events.skipped.protected`, and logged with the event type and the link. Changing the list at runtime is a federation event with the identity that acted, like every other change to a grant or policy.

## Consequences

- Personal data can cross an organization boundary, but only where an operator wrote down which event types may carry it and for which link.
- The consumer must register the event type with compliance metadata so that the values are protected again; an event type the consumer does not protect arrives in the clear, which is why the opt-in is an operator decision on the producer and documented as such.
- A producer that cannot release a value (the subject key was erased) sends what release yields for an erased subject, not the original value.
