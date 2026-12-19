<!-- cratis-ai-managed: skills/cratis-screenplay-accept-model/references/slice-readiness.md -->
# Slice readiness through MCP

Use the read-only MCP query `slice-readiness` for a per-slice status board before a handoff or a Stage render. It reports six independent steps for each slice, in address order, from one source snapshot. The steps are evidence, not a deployment decision, and they do not replace running specifications or `cratis render --check`.

## Arguments

| Argument | Use |
| --- | --- |
| `scope` | A unique module, feature or slice address. |
| `document` | A root-relative `.play` path. It limits which slices are listed, not the evidence considered for each. |
| `offset`, `limit` | Paging; `limit` defaults to 50, maximum 200. A nonzero `offset` needs the first page's `sourceRevision` as `expectedSourceRevision`. |
| `includeExecution` | `true` runs the slice's specifications for the `specs` step. |
| `admission`, `expectedToolVersion`, `expectedTargetVersion` | Caller-supplied Stage admission evidence, for the `stageAdmission` step. |

Each `page.items` entry carries `sliceAddress`, `sourceRevision` and `steps`. Each step has `step`, `status` (`pass`, `fail` or `unknown`), `evidence` and `reason`.

## The six steps

| Step | Result |
| --- | --- |
| `authoring` | Authoring errors located in the slice. The response also summarizes application-wide diagnostics. |
| `binds` | A binding error attributed to the slice fails it. Binding blocked elsewhere is `unknown`. |
| `obligations` | Authored matches for the specification obligation rules. This is not execution or full coverage. |
| `specs` | Runs the slice's specifications in memory with the reference runner only when `includeExecution` is `true`. Otherwise, and for disabled, unbound, unsupported, absent, cancelled or timed-out execution, it is `unknown`. |
| `stageAdmission` | Passes only on matching caller-supplied evidence. Screenplay does not run `cratis render --check` and does not infer admission from an application-level result. |
| `implementations` | Always `unknown` until Cratis/Screenplay#307 defines the implementation lock contract. |

## Supply Stage admission evidence

`admission` is an array of up to 256 records. Each has a unique `sliceAddress`, `sourceRevision`, `toolVersion`, `targetVersion` and `status` (`pass`, `fail` or `skipped`).

A record counts only when its `sourceRevision` equals the snapshot's and its versions equal the request's `expectedToolVersion` and `expectedTargetVersion`. Without expected versions, with a revision or version mismatch, with no record for the slice, or with a `skipped` result, the step is `unknown`. A matching verdict is labeled `caller-supplied`, not independently verified.

Take the verdict from your own render check on the same source revision, then pass it in. Do not copy a result from an earlier revision.
