<!-- cratis-ai-managed: skills/cratis-screenplay-accept-model/references/mcp-paging.md -->
# MCP paging

## Contents

- Continuation tokens

## Continuation tokens

Page with `offset` and `limit`.

On continuation echo the tool's token. A changed input refuses.

Tokens:

- `expectedSourceRevision` (the response's `sourceRevision`) for `run-specifications`, `semantic-diff`, `find-specification-obligations`, `find-assertion-gaps`, `diagnostics`, `find-modeling-smells` and `trace-lineage`;
- `expectedNotesRevision` (`notesRevision`) for `list-model-notes`;
- `expectedReleaseBaselineRevision` for `list-release-baseline`;
- `expectedStateRevision` for `workspace-state`;
- `expectedRevision` (the workspace `revision`, always required) for `read-workspace`.
