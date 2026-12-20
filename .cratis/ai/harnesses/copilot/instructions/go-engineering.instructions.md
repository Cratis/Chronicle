---
profile: framework
applyTo: "**/*.go,**/go.mod,**/go.sum"
paths:
  - "**/*.go"
  - "**/go.mod"
  - "**/go.sum"
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/go-engineering.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Go framework parity and module releases

The repository's own documentation defines module paths, layout, gate commands, release configuration and the C# parity target; this rule adds the non-negotiables.

## Preserve the product contract

- Inspect the owning C# API, implementation and tests at the parity target before changing a Go port, and translate idiomatically (context and errors, constructors and options, explicit registration); never change a sibling implementation to suit the port.
- Preserve routes, verbs, contracted camelCase JSON, envelopes, UUID byte order, protobuf fields and RPCs, tenancy, event ordering, and retry and checkpoint semantics, because consumers of every port share the wire.
- Record each deliberate divergence in the parity documentation with source revision, Go surface, status, executable evidence and caller migration impact. A compile check is not wire, streaming or lifecycle parity, and a limited conformance result never claims whole-product parity.
- Fail unsupported behavior explicitly, never as a no-op success, because a silent no-op lets a spec pass on work that never happened.

## Release compatibility

- Review signatures, interface growth, struct comparability, wrapped errors, defaults and wire behavior; API-diff tools supplement consumer tests.
- Release a breaking v0 change as a minor bump with migration notes, and from v1 plan a major version with a `/vN` module path across imports, examples and consumers.
- Tag root modules `vX.Y.Z` only through the configured release workflow; never create a duplicate manual release or move a tag, and give nested modules an explicitly reviewed tag policy.
- Correct a bad release with a newer release and documented retractions, never by retagging, not even for slow proxy indexing, because the module proxy and checksum database keep the first content of a version forever.
- Verify consumption without workspace or `replace` help, reporting tag availability, module download, consumer compilation and indexing as separate results.
