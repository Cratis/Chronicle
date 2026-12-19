---
name: cratis-modeling-review-event-model
description: Use when critiquing an existing event model or its implementation (a sketch, code, a Screenplay model or a running Chronicle store) for event-modeling and event-sourcing mistakes, and reporting consequence-ranked findings without changing anything. Not for designing slices or tracing the impact of a changed rule (use cratis-modeling-design-event-model), reconstructing what existing code does (cratis-modeling-trace-existing-behavior) or deciding whether a Screenplay revision is accepted (cratis-screenplay-accept-model).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/SKILL.md -->

# Review an event model or its implementation

## Contents

- How a review works
- When to use it
- Default path
- Report findings
- Judgment rules
- Capability catalog

## How a review works

Skills named below: `cratis-arc-*` and `cratis-chronicle-*` are in profile `cratis/application` (`cratis-chronicle-cli-operations`: `cratis/cli`); `cratis-screenplay-*` in `cratis/screenplay`.

A review asks whether the recorded facts, the histories they are appended to and the consumers that read them deliver the outcomes the owner agreed, and how a concrete failure could occur. It is read-only: findings are recommendations; the owner decides and the owning task makes the change.

SDK defaults decide several findings: whether the first append into a scope is checked, which stored ids a rename changes, and which reads are guarded. Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Each evidence kind proves only what it shows:

| Evidence | Lets you check | Cannot show |
| --- | --- | --- |
| Sketch or timeline | Fact meaning, addressing, value origin, decision boundaries | Enforcement, retries, stored identity |
| Agreed example with code | Also where rules are enforced, how facts are appended and how effects are delivered | What the stored history actually contains |
| Screenplay model | Also mechanical evidence: source checks, smells, assertion gaps, lineage, contract changes | Behavior of the code built from it |
| Read access to a running Chronicle store | Also the actual history: repeats, volume, stored event type and observer ids | Intent, or why a fact was recorded |

Runtime behavior a reviewer relies on:

- **Facts are immutable and views are rebuilt from them.** A projection or reducer rebuilds its read model by reprocessing history, so anything a view mapping does runs again on rebuild.
- **Observers keep a position under a stored id.** A reactor, reducer or projection with a new id is a new observer. By default it catches up from the start of its sequence as ordinary delivery, not replay; a reactor can instead be marked start-at-tail for its first registration. Default observer ids derive from the type or module name, so a rename or move changes them unless pinned (`cratis-chronicle-react-to-fact`).
- **Replay is not recovery.** Replay (observer rewind, redaction or revision) re-delivers history, and a once-only marking skips handlers only during replay. Recovery of a failed partition re-delivers as ordinary observation, so a handler can run again after its side effect completed. A delivery identity stays the same across re-deliveries; nothing provides exactly-once execution.
- **Event types are stored by id and generation.** Whether renaming a type changes its stored id depends on the SDK's default id rule (`cratis-chronicle-record-event`); an explicit id never changes with a rename. Appended events keep their stored id and generation.
- **Only an append-time guard makes a decision safe.** An append guard over the decision's reads, or a kernel constraint, refuses a competing change at commit. A preflight read alone does not. The default optimistic check also skips the first append into a scope (the first event for a new event source, or the first with a new event source type, stream type or stream id) unless the application or that append opts into the first-append check.
- **Aggregations see events, not transitions.** A counter or other event-driven aggregate applies every event it receives; a duplicate "added" or "closed" drifts it, and rebuilding reproduces the drift.

## When to use it

Use it to critique a sketch, an agreed example with code, a Screenplay model or a store with recorded history.

- Nothing to review yet, or designing a slice or the impact of a changed rule: use `cratis-modeling-design-event-model`.
- Reconstructing what existing code or a shipped system does, rather than judging it: use `cratis-modeling-trace-existing-behavior`.
- Deciding whether a Screenplay model revision is accepted for implementation: use `cratis-screenplay-accept-model`. A review can inform acceptance but never confers it.
- Designing Screenplay streams and their consistency rules: use `cratis-screenplay-streams-and-consistency`.
- An accepted event appears not to reach a known observer: use `cratis-chronicle-inspect-observer`.
- Gating a release or deployment against a live store: use `cratis-chronicle-cli-operations`.

## Default path

Names are illustrative: a training provider registers attendees, enrolls them on seat-limited courses and sends a welcome email.

1. **Pin the subject.** Choose one outcome that matters to a caller, such as "the coordinator registers Ada and sees her in the Attendees list". Record the exact revision examined: commit, model revision, or event store and namespace. Done when the outcome and revision are written at the top of the report.
2. **Collect the minimum chain.** Identify only the command or trigger, its decision inputs, the appended fact with the event source it is appended to, the consumers (views, reactions) and any external effect needed to explain the outcome. Done when each link names a concrete element, or is marked unknown.
3. **Gather mechanical evidence that is available, read-only.** For a Screenplay model, run the scoped source check, `find-modeling-smells` and `find-assertion-gaps`, and trace the lineage of any value whose origin is in doubt. With store access, start with metadata: event types, positions and counts for one bounded range. Read events only with the owner's explicit approval, for one named event source from a chosen starting position; every `events get` read fetches payloads. Treat tool output as prompts for questions, not findings. Done when each tool has returned a result or is recorded as not run, with the reason and the range read.
4. **Ask the review questions in catalog order:** what the fact tells its consumers; whose history changes; whether the slice can deliver its promise; who may do it; where the decision is enforced; what happens on rebuild or retry; whether stored history keeps its meaning; whether the log holds only facts. With only a sketch, skip the runtime questions. Done when every question group is marked examined, skipped or not applicable.
5. **Confirm each candidate.** Keep it only when an agreed outcome fails or you can state a concrete failure sequence. When intent, guard or destination is unknown, ask the one question that would settle it. Done when every candidate is kept, dropped or turned into one open question.
6. **Report** findings in order of consequence (see Report findings), and name what was not examined.
7. **Stop.** Make no changes, because a review informs the owner's decision rather than making it. Where evidence is missing, recommend a contrasting executable example. Obtain approval before implementing it or running anything that mutates a model or store.

## Report findings

Give each finding a title naming the affected element and the failure. Then state what was observed, what is inferred, which agreed outcome fails or how the failure occurs, the smallest correction and the skill that owns it.

> **RegisterAttendee: blank name accepted.** Observed: the agreed example requires refusal with no append, but the server response and the attendee's history show a blank name accepted and recorded. The form blocks submission, so only callers outside the form are affected. Correction: keep the form feedback and enforce the name rule on the server command (`cratis-arc-validate-command`).

When nothing consequential emerges, report "no findings in the examined path" and list what was not examined.

## Judgment rules

- A suspicious name alone is not a finding. An `…Updated` event can be a precise correction; ask what its consumers must tell apart.
- Smells and completeness warnings are questions. Identical syntax does not prove identical business meaning.
- Separate observed results from inference. Do not report a race until you have located the guard actually applied, or asked which guard covers the decision.
- An empty handler is not evidence of missing validation. Inspect the command's whole execute path, including its validators.
- Several actions on one screen, or alternatives that select only one command, do not imply partial execution.
- Similar symptoms do not establish a common cause.
- A recommended contrasting example is a recommendation, not a requirement for finishing the review.

## Capability catalog

### Model questions

Read [model findings](references/model-findings.md) for the failure, the evidence that settles it and the correction.

| Question | Finding when | Owning skill |
| --- | --- | --- |
| Business act or generic change | Consumers must compare snapshots to tell, for example, a registration from a spelling correction | `cratis-modeling-design-event-model` |
| Request or result | A fact is recorded for a request whether or not it succeeded | `cratis-chronicle-record-event` |
| Derived value recorded as a fact | A total derivable from other facts is stored separately and can disagree | `cratis-chronicle-project-view` |
| Entity copy instead of fact data | The whole entity is serialized on each change, or a payload id repeats the append address | `cratis-chronicle-record-event` |
| Collection used as one history | All instances share one event source id only so they can be listed | `cratis-chronicle-record-event` |
| Reference mistaken for a destination | A decision relies on facts that were never appended to the history it reads | `cratis-chronicle-protect-decision` |
| Missing value origin | A promised value has no input, trusted context, prior fact or agreed derivation | `cratis-modeling-design-event-model` |
| Observation mistaken for follow-up | Seeing an external fact is counted as proof that a local effect happened | `cratis-modeling-design-event-model` |
| Whose decision | Cases with different actors or intents share one command and so share its rights | `cratis-modeling-design-event-model` |
| One promise, independent requests | One all-or-nothing outcome is split across separate commits | `cratis-modeling-design-event-model` |
| Unread or duplicated payload | A property nothing reads, identical property sets produced by different commands, or wide fan-out or fan-in | `cratis-modeling-design-event-model` |
| Promise without a gate | A stated "cannot" has no gate, or a gated operation has no denial case of its own | `cratis-screenplay-declare-slice` |
| Caller chooses whose data | A query returns rows by a caller-supplied id that no gate ties to the caller | `cratis-screenplay-declare-slice` |
| Public by accident | An anonymous or missing gate on an operation the owner did not name public | `cratis-screenplay-declare-slice` |
| Automation that is refused | A reaction invokes a gated command without declaring its identity | `cratis-screenplay-model-automation` |

### Implementation questions

Read [implementation findings](references/implementation-findings.md) for each failure sequence and correction.

| Question | Finding when | Owning skill |
| --- | --- | --- |
| Only the form refuses | The server accepts input that the agreed example refuses | `cratis-arc-validate-command` |
| Unguarded decision read | The read that decides is not covered by an append-time guard, so a competing change slips through | `cratis-chronicle-protect-decision` |
| First append into a scope unchecked | A decision opens a new event source or stream and relies on the default optimistic check, which does not check that append | `cratis-chronicle-protect-decision` |
| Uniqueness or lifecycle end checked before append | A preflight lookup stands in for a unique or one-per-lifecycle constraint, or for closing the stream when the lifecycle ends | `cratis-chronicle-constrain-append` |
| Side effect in a view | A projection or reducer mapping calls an external service, so a rebuild repeats it | `cratis-chronicle-project-view`, `cratis-chronicle-react-to-fact` |
| Retry repeats an effect | An effect is not keyed by a stable delivery identity, or relies on once-only marking to stop recovery | `cratis-chronicle-react-to-fact` |
| New observer repeats history | A reactor's stored id changed through a rename, so a new observer catches up and repeats side effects | `cratis-chronicle-react-to-fact` |
| Stored event identity changed or reused | A rename changes the stored event type id, or an old id is reused for a different fact | `cratis-chronicle-evolve-event` |
| Stored shape changed in place | A stored generation's schema changes without a new generation | `cratis-chronicle-evolve-event` |
| Deletion offered as undo or erasure | A business reversal, a mistaken record or a privacy request is handled by removing history or hiding a row | `cratis-chronicle-record-event`, `cratis-chronicle-protect-personal-data` |
| Counter fed by non-transitions | The producing command appends "added" or "closed" when nothing changed | `cratis-chronicle-project-view` |

Before reporting an unguarded read, find the guard actually applied. Some backends guard a command's decision reads without any code in the handler; the section "Decision reads" in your language reference says whether this SDK does and how it is switched off. In a Screenplay model, view reads are protected only under the application-root `command reads protected` declaration; a command cannot combine protected reads with a `concurrency` block, and reads that cannot be protected are refused rather than left unguarded.

### Event-log hygiene questions

Read [event-log hygiene](references/event-log-hygiene.md) when the log is large, a counter drifts, or commands are fed by webhooks, polls, sweeps, retries or classifiers.

| Question | Finding when |
| --- | --- |
| Non-facts in the log | Ticks, heartbeats, trigger signals, freshness timestamps, telemetry, non-answers or retry bookkeeping are appended as events |
| Repeats from observation commands | The same observation appended twice in a row on one stream |
| Change names that do not change | A `…Changed` event can be appended with nothing changed, or one broad event restates several facts |
| Volume above budget | Measured events per lifecycle or per day far exceed what the modeled facts explain |

### Structural shapes

Read [structural shapes](references/structural-shapes.md) after the model questions when the examined part spans several slices, to check counts: commands per submission, facts per command, facts per view, specifications per slice and facts two entities share.

### Business-language review

Read [business-language review](references/business-review.md) when the report's reader is a business owner: each finding becomes a question free of modeling terms.

### Resilience review

Use this off-path review only when the question is what still works when a dependency or business condition changes. Run the [read-only resilience review](references/resilience-review.md).

Read [provenance](references/provenance.md) when checking attribution.

### Screenplay evidence

All read-only. Read [Screenplay model evidence](references/screenplay-evidence.md) for each command and tool, its options and what its result cannot show.

| Evidence | Answers |
| --- | --- |
| Source check, gate and completeness checks | Whether the examined part compiles, and opt-in gaps such as unsupplied view fields, unconsumed events and a privileged reaction reachable by an unprivileged caller |
| Specifications and obligations | Which outcomes have an executable example, and which declarations lack one |
| Lineage and dependencies | Where a value comes from, dependency cycles and declarations nothing references |
| Revision comparison | Contract-breaking event changes, changed stored enumeration numbers and changed agent exposure |
| Release baseline | Whether admitted released event revisions are unchanged |
| Modeling smells | Naming, duplication, fan-out and unread-property questions |
| Code and rendered output | Whether C# source or committed rendered code still matches the model |
| Studio board | The same findings on the board, plus storylines, a caller preview and value tracing |

Two results are easy to over-read:

- **A passing baseline check.** It also passes when no baseline exists. Claim that released contracts are preserved only when `list-release-baseline` reports a baseline revision with at least one entry, and lists the events under review as unchanged.
- **A clean smell or findings result.** Unread-property detection cannot see into code bodies, and a board result of `indeterminate` means the check could not run.

### Chronicle store evidence

All read-only; the full command catalog is in `cratis-chronicle-cli-operations`. Default to metadata over a bounded range, from `conform-namespace`. Stored payloads and event source ids can hold personal data, and `events get` fetches payloads in every output format. Run it only after the owner explicitly approves reading payloads for one event source they named, and keep payloads out of the report.

| Command | Use when |
| --- | --- |
| `cratis screenplay conform-namespace <model root> --max-events <count>` | Compare a Screenplay model with what one store, namespace and sequence recorded: registered event types, appended counts per command and reactor, and reactor subscriptions. It reads metadata only, never payloads |
| `cratis chronicle events get --event-source-id <id> --event-type <types> --from <number> -o json` | Payload read, only with explicit approval: read one agreed event source's events, to check content and consecutive repeats |
| `cratis chronicle events tail` | Highest used sequence number, overall or with `--event-type` or `--event-source-id`; not a count |
| `cratis chronicle event-types list` and `show` | Stored event type ids and generations |
| `cratis chronicle observers list` and `show` | Compare stored observer ids and positions with the ids the code declares |
| `cratis chronicle failed-partitions list` and `show` | Partitions whose recovery will re-deliver events |
| `cratis chronicle read-models get <read-model> <key>` and `snapshots` | One view instance's current state or captured snapshots, to compare with the fold of its stream |
| `cratis chronicle projections show <identifier>` | Which events and mappings feed a view |
| `cratis chronicle streams closed list` | Which scopes are closed to further appends |
| `cratis chronicle check-release --release <file>` | Check, without registering anything, whether a release is compatible with the store: kernel version, wire contracts and event type registrations |

Limits of these reads:

- **`events get` always fetches payloads and is bounded only from below.** `-o plain` hides payloads from the output but does not stop them being fetched, so it is not a metadata-only read. `--from` limits what is fetched. `--to` is applied after the fetch, so it shortens the output, not the read. Always pass `--event-source-id`, and take `--from` from `events tail --event-source-id <id>` minus the number of events wanted. It selects by event source id and event type only; it cannot select one stream type or stream id.
- **`conform-namespace` stops at `--max-events`** and at the tail captured when it starts. Events beyond the bound are unexamined, and the report says the coverage is partial. It attributes events to commands and reactors through their causation, and does not check payloads or prove behavior.
- **Repeats are leads.** Two identical consecutive payloads show that something appended twice, not why. Confirm the producing command before reporting it.

Some SDKs can also compare declared artifacts with the store before registration and report likely identity drift; see "Identity drift check" in your language reference.
