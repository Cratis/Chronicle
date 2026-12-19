---
profile: framework
applyTo: "**/*.py,**/pyproject.toml"
paths:
  - "**/*.py"
  - "**/pyproject.toml"
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/python-engineering.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Python framework parity and releases

The repository's own documentation defines package layout, gate commands, release configuration and the C# parity target; this rule adds the non-negotiables for a Cratis Python library.

## Preserve the product contract

- Inspect the owning C# API, implementation and tests at the parity target before changing a Python port, and translate idiomatically (decorators, dataclasses, `async`, context managers); never change a sibling implementation to suit the port.
- Preserve routes, verbs, camelCase JSON, result envelopes, UUID byte order, protobuf fields and RPCs, tenancy, event ordering, and retry and checkpoint semantics, because every port shares the wire.
- Record each deliberate divergence and each unsupported feature in the repository's coverage or limits page with its surface, status and caller impact; update it in the same change. A passing unit test is not wire, streaming or lifecycle parity.
- Fail unsupported behavior explicitly, never as a no-op success, because a silent no-op lets a spec pass on work that never happened.
- Never edit generated code (gRPC stubs, TypeScript proxies); change its inputs and generator.

## Public surface and packaging

- Export a deliberate public API (`__all__`), keep implementation in private modules, and treat every exported name, decorator option, wire shape and CLI option as a contract with consumers: label a removal, rename or changed default as breaking.
- Add a dependency only with bounds a consumer can resolve; never leave a path, editable or workspace-only dependency in published metadata, and never pin a commit that has not merged.
- Derive the version from the release tag through the configured build backend; never hand-edit it or move a tag. Correct a bad release with a newer one, because an index keeps the first content of a version forever.
- Verify consumption from a clean virtual environment: build the wheel and sdist, install the wheel without the source tree, and import the public API, reporting build, install and import as separate results.
