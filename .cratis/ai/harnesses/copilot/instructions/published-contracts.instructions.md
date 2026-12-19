---
applyTo: "**/contracts/**,**/vectors/**,**/*vectors*.json,**/*.proto,**/*.schema.json"
paths:
  - "**/contracts/**"
  - "**/vectors/**"
  - "**/*vectors*.json"
  - "**/*.proto"
  - "**/*.schema.json"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/published-contracts.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Published contracts

A published contract is a specification other repositories implement (wire format, protocol profile, authorization or trust-boundary specification), usually with conformance vectors. Read this before changing behavior on such a surface even where these globs do not match the source.

- Find the governing specification and its vectors before changing the behavior, and cite both by name and revision in the issue and the pull request comment; state explicitly when none exists, because silence is not "no contract".
- Let the contract win: follow the vector, or change the contract through its owner first and re-pin. Never change the implementation alone to disagree with it, and never edit a pinned vector to make a spec pass.
- Pin a revision of the vectors and run every vector as an executable spec in CI, failing when zero load, because reading vectors is not verification.
- Review the diff against the cited contract; an uncited behavior change or a conflict with a vector on such a surface is a blocking finding.
- Bump the vector pin in its own commit so the behavior change it carries is reviewable.
