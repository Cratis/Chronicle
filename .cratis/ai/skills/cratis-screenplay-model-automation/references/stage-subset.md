<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/references/stage-subset.md -->
# Check automation against the Stage target

Use `cratis-stage-run-sandbox` or `cratis-stage-render-slice` for the intended target. Check admission separately from specification success, artifact generation and live verification. An omitted or unsupported scenario is not a pass.

| Target | What it admits and promises |
| --- | --- |
| Screenplay reference runner | Settles declarative event reactions, explicit application/startup/shutdown signals, due clock occurrences and named redelivery. Script reaction ability answers; the CLI does not call the provider. |
| Stage semantic Host | Settles event reactions with the initiating command in a single tail-guarded commit, or refuses it. Supports declarative `from`, `where` and `runs as`; not clock, application, startup or shutdown reactions, opaque bodies or reaction ability calls. |
| Stage in-memory specification executor | Settles event reactions and named redelivery, and supplies explicit signals and due clock occurrences without building an app. Stops at an unhandled rejection or unsupported effect, including reaction ability answers. Givens do not count toward its 1,000-new-fact limit. It does not model asynchronous partitions. |
| Rendered application: event reactors | Chronicle observers run independently after the initiating commit. Failed partitions can retry; a newly registered observer catches up. `OnceOnly` prevents replay, not repeated ordinary deliveries. |
| Rendered application: occurrence handlers | Admits a narrow C# application-trigger subset. Application code records the typed signal explicitly; this is not a startup hook, schedule or public endpoint. See Recording an application signal below. |
| Generated specifications | Admits selected single-hop event-append and redelivery cases. A redelivery with refusal branches requires a settlement harness instead. No generated `when trigger`, `when clock`, or lifecycle specifications. |

## Event reactions in generated applications

- Keep one effect shape per triggering event where possible. A single trigger can mix productions and invocations, but not direct productions with an event-producing refusal branch. Splitting mixed effects across triggers on the same event is refused. With `reaction batches atomic`, keep at most one direct-production trigger per event: Chronicle appends the returned batch as a unit, separately from invoked commands and any selected refusal branch's batch. For a mixed handler, the command result plumbing uses stable per-delivery keys for its direct appends; this does not deduplicate command effects.
- A gated command needs an appropriate system principal to succeed. `runs as system` can carry roles, not claim-reading or opaque gates. A refusal branch is not a retry or rollback policy for a previously committed command.
- An attached C# reaction body needs one event trigger, no declarative effects, `reads` or `runs as`, and a verified reaction-effect attachment. Supported `from` and `where` filters still apply. Return an ordered event or command result through the generated reactor contract. The semantic Host does not execute bodies; a separately hosted Screenplay reference run needs a trusted, content-verified body and a body provider.
- Generated event scenarios need portable fixtures and exactly one selected trigger. In particular, fan-out, deeper cascades, multiple invocations, reaction `$context` and read-model/query assertions need a separate harness. Renderer warnings can omit specific scenarios while still emitting production artifacts.

## Recording an application signal

Declare a typed application trigger and handle it in an Automation slice. This example produces one fact on the addressed member. The `when trigger` scenario exercises reference behavior only.

```play
trigger WelcomeReviewRequested
  memberId Uuid

module Induction
  feature Reviews
    slice Automation ScheduleWelcomeReview
      event WelcomeReviewDue

      reaction ReviewWelcomesOnRequest
        when WelcomeReviewRequested
          memberId
          produces WelcomeReviewDue
            for memberId

      specification ReviewingWelcomesOnRequest
        when trigger WelcomeReviewRequested
          memberId = "11111111-1111-4111-8111-111111111111"
        then WelcomeReviewDue
          for "11111111-1111-4111-8111-111111111111"
```

The renderer requires one named trigger, one handler for it, and at least one direct `produces` with explicit `for` or one `invokes`. Map trigger properties or literals only. No protected or personal payload members (including nested values), `where`, `from`, event context, `on refused`, or production-only `runs as`. An authorization-gated command needs `runs as system` and supported gates.

In the generated C# application, record the generated trigger payload with `IOccurrences.Record(payload, idempotencyId)` in the intended namespace. Reuse a stable ingress identity on retries and check the recording result. No handler runs merely because the trigger was declared. The kernel must support effect receipts: no fallback appends without one.

The handler commits direct productions and one stable receipt together in the recording namespace. It then invokes commands in model order with separate atomic receipts for each command. Redelivery skips already receipted effects and resumes the remaining ones. Reordering invocations changes their effect keys. Terminal business refusal is receipted, stops later invocations and fails the handler even on redelivery; authorization failure and exceptions are not receipted. This is not exactly-once delivery, and external effects still need their own idempotency.

## Lifecycles

| Input or capability | Screenplay reference | Stage Host | Rendered application |
| --- | --- | --- | --- |
| `entering invokes <Command>` | Compares the command name, without running it | Fills the identifier from the subject key and other nongenerated inputs from the followed read model by matching name and type | Fills key and matching fields; refuses an input without a same-name/type member |
| Workflow command action | Records the invocation and walks its simulated outlet | Fills the identifier from the subject key; other inputs use fan-out item values first, then the subject snapshot | Admits commands with no other request inputs |
| Lifecycle ability call | Models entry or action in the scenario | Needs an enabled ability backend; durable state-entry or workflow calls, with asynchronous answers via workflows | Refused |

Stage admits one workflow trigger (split multiple triggers), no scheduled workflow triggers, and no nested `foreach`; a `foreach` must be gathered by exactly one `join`. Rendering refuses a workflow with a `compute` node (`STAGE-LIFECYCLE-013`); the Stage Host runs one, within the limits below. It also refuses fan-out (`foreach`/`join`), computed actions, ability calls in actions or state entries, approvals decided by a policy or by a persona the realization profile does not map to a caller, and decisions that compare anything but a text, number or flag member of the subject read model (`STAGE-LIFECYCLE-010`). An `approval ... by <Persona>` renders as a command per approval, authorized for the persona, plus a query of the approvals waiting for the caller. Rendered transition guards require plain text, number or flag members. For state recovery on rendered grain activation, project one required text `Status` with values matching the declared states; without a uniquely recognized state member, activation falls back to the initial state. The Host derives state from facts but does not replay historical entry effects into new work. Retaining workflow run facts is separate from recovering active-run tracking; do not treat the sandbox as durable business process storage.

A `compute` node in the Stage Host:

- **Reads a snapshot, not current state:** the subject row, key, triggering event values and occurrence time recorded when the run started, plus the recorded outputs of earlier nodes. The tenant is always null. A start whose trigger data exceeds 32 KiB is refused.
- **Can run more than once:** a recorded result is reused on resume, but an unrecorded attempt runs again. Keep the body pure.
- **Never handles protected values:** Stage refuses the workflow (`STAGE-LIFECYCLE-013`) when the subject read model, the triggering event, the returned fields or the returns of an ability it invokes contain personal data or a secret, also inside a composite type.
- **Needs one kind of start:** an event-triggered workflow with a `compute` node cannot also be started by a state entry (`STAGE-LIFECYCLE-013`).
