<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/side-car-migration.md -->
# Replace legacy behavior one slice at a time

Use this path only for an incremental replacement. Agree with the legacy and new owners which features and schema changes are frozen, for how long, and who can approve exceptions. A legacy row shows what happened; it cannot establish why it was allowed. Settle that with the decision owner before making it a new rule.

For each slice, agree the fact and identity mapping, source of truth, checkpoint and duplicate handling. Feed only agreed facts across a translation boundary and reconcile counts and identities before relying on the new view. Shadow processing must not perform live business side effects.

To compare decisions on live traffic before cutover, the Prologue extractor can shadow commands. Add rules under `prologue.shadowing` in `cratis-prologue.json`. Each rule names a `shape` (`METHOD /path`, with identities generalized to `{id}`) or a `route` template, plus an absolute `http` or `https` `destination` for the rebuilt slice. Add `forwardHeaders` only for headers the new system must receive. Shadowing requires `prologue.prologueId` and the `Api` output, because parity is reported to the Receiver. The first matching rule is used, and a rule with both `shape` and `route` must match both. The extractor refuses to start with an invalid rule.

- Only `POST`, `PUT`, `PATCH` and `DELETE` are mirrored, after the legacy system has answered with a success or a refusal. The caller always gets the legacy answer.
- Only allowlisted headers are copied, so `Authorization`, cookies and tokens are dropped unless forwarded. The destination receives request bodies: shadow only to a system you control.
- Each answer is classified as accepted (2xx, 3xx) or refused (4xx, 5xx). The outcome is **Matched**, **Mismatched**, **Unavailable** (no answer within 10 seconds, or 502, 503 or 504; never counted as a mismatch) or **Skipped** (a body over 1 MiB or chunked, or past the shared `prologue.shadowQueueBytes` budget).
- Beyond 512 copies waiting for a slot, a request is not mirrored and nothing is reported. Reconcile parity counts with legacy traffic before trusting them.

A match says both systems decided the same way, not that they recorded the same facts. Reconcile facts and views separately.

The Prologue Workbench's Rebuild step tracks this: each slice moves Observed, Modeled, Built, Shadowing, Cut over. Each parity difference is either accepted or marked to be matched to the legacy behavior, and a slice cannot cut over while differences are open or before its first comparison.

Name the routing owner and write down the switch and rollback criteria (for example, missing accepted results or unreconciled writes). With explicit authority, move one slice's traffic, check its accepted cases and reconcile both sides before moving the next one. On failure, stop rollout and have the routing owner send traffic back to the prior implementation using the agreed switch. Know how writes made since cutover will be reconciled before switching; if reversal would lose or duplicate them, stop and get a recovery decision rather than replaying blindly.
