<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/consume.md -->
# Consume an extension package

Declare the system using the approved package name. Omit the version selector to resolve the latest release when first locking it.

```play
system Payments
  extension "cratis/stripe"
```

From the model workspace, run `cratis extension restore` to resolve a newly added reference and populate the digest-keyed cache. Review `screenplay.lock` (including the artifact digest and contract hash) and commit it with the reference. The compiler consumes the restored contract for that lock, not a fresh release lookup; a resolved contract alone does not prove a compatible backend loaded.

Use `cratis extension restore --locked` in CI; it never writes the lock. To prepare for offline restore, run `cratis extension vendor ./vendor` on a trusted setup, then `cratis extension restore --locked --source ./vendor` on the offline setup. The vendor folder contains the pinned packages and signatures; the cache is the local restored store, not the reviewable lock.

A changed digest or contract, altered or unallowed publisher, or bad signature is a refusal. Fail the gate and report it to the owner; review a proposed package and lock diff rather than relocking or adding publisher trust to make CI pass. For package readiness, use the strict verification step in the authoring skill.
