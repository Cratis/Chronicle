---
id: 0040-federation-trusts-an-authority-it-does-not-run
title: Let a kernel admit and dial peers whose certificates an operator product issues, by trusting a root from a file
status: proposed
stage: none
class: contract
reversibility: moderate
proposed: 2026-12-14
applies-to:
  - Source/Kernel/Core/Federation/**
  - Source/Kernel/Core/Configuration/FederationTrustOptions.cs
  - Source/Kernel/Core/Configuration/FederationDialOptions.cs
  - Documentation/hosting/configuration/federation.md
---

<!-- markdownlint-disable-next-line MD025 -->
# Let a kernel admit and dial peers whose certificates an operator product issues, by trusting a root from a file

Proposed on 2026-12-14. It extends [decision 0032](./0032-hosted-federation-with-a-kernel-issued-certificate-authority.md) and removes nothing it decided.

## Context

Decision 0032 makes the kernel the certificate authority for hosted federation. That fits an operator that runs only Chronicle. An operator
product that connects customer environments (Cratis Direct, with the Stage Manager that runs in each) has more than one component to
enroll: the kernel, and the Stage Manager beside it. Making each its own enrollment, in its own interface, with its own authority, is
what the product set out to avoid. The product needs **one authority and one enrollment code** that issue the identity of every
component, and a kernel that accepts an identity it did not issue.

## Decision

1. **A kernel can trust the root of an authority it does not run.** `Federation:Trust:RootPath` names the certificate of the root, as PEM or DER,
   and `Federation:Trust:Domain` the trust domain the identities of admitted peers must name. The file is read again when it changes.
   With neither set nothing changes.
2. **Admission by chain, domain and policy.** A client certificate that chains to the trusted root with the client-authentication usage,
   whose identity is `spiffe://<domain>/customer/<subject>/kernel/<instance>`, is admitted when the policy of its subject allows the link. The
   policy is decided by the operator and never by the certificate, as in decision 0032. The role segment stays `kernel`: an identity the
   product issues to another component of the same environment, such as a Stage Manager, is refused here.
3. **No registry of what the authority issued.** The authority is outside the kernel, so a certificate stops working by expiring (the
   authority issues short lifetimes and refuses to renew), or by suspending or revoking the policy of its subject, which takes effect at
   once. That is weaker than the registry check of decision 0032 item 5, and it is the price of an authority the kernel does not run.
4. **Both kinds of peer can be admitted.** A certificate that does not chain to the trusted root is decided as before by the hosted
   authority, when it is enabled. A kernel can therefore keep its enrolled peers while the operator moves them over.
5. **A dialing kernel can take its identity from files.** `Federation:Dial:IdentityPath` (PKCS#12), `IdentityPasswordPath`, `TrustRootPath`
   and `Endpoint` give the identity, the root the dialed server must chain to and the address. The identity is read again when its file
   changes, so the component that renews it writes a new file and nothing restarts. The kernel never renews it and records nothing.
6. **The listener certificate is the operator's.** With no hosted authority the listener presents the certificate at
   `Federation:CertificatePath`, as before. The operator issues it from the same authority, so a dialer that trusts the root accepts the server.

## Out of scope

- An authority that issues the identity of a component other than a kernel. That belongs to the operator product.
- Moving files, requests or secrets over the federation connection. Federation carries events; a product that needs more runs its own listener.

## Consequences

- An operator product can run one authority, hand out one enrollment code and have both its kernel and its other components connect over
  mutual TLS, with Chronicle verifying the kernel's certificate and holding no second authority.
- The kernel holds no key of the authority and issues nothing for it, so there is no new key custody in Chronicle.
- Revocation is by policy and by short lifetimes only.
