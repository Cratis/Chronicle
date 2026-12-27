---
name: cratis-choreography-run-workflow
description: "Use when a service that has deliberately chosen Orleans (mainly Cratis's own services, libraries and tools) needs a durable workflow that branches, waits for a person, an event or a deadline, or fans out over items, and must survive restarts: write, host and test a Choreography workflow. Not the default for applications: they build on Arc, Chronicle and Components and model a multi-step process, including waits and deadlines, with facts, reactors and a work-list read model (`cratis-chronicle-react-to-fact`). Not for resumable background steps (`cratis-orleans-jobs`)."
---
<!-- cratis-ai-managed: skills/cratis-choreography-run-workflow/SKILL.md -->

# Run a durable workflow

## Contents

- What a workflow is
- Is a workflow the right shape
- Default path
- Rules that keep a run correct
- Failure and undoing completed work
- Anti-patterns
- Verify
- Reference index

Choreography is the Orleans toolkit for Cratis's own services, libraries and tools, and this skill is installed by the engineering profiles. An application builds on Arc, Chronicle and Components and models a multi-step process, including waits and deadlines, with facts, reactors and a work-list read model (`cratis-chronicle-react-to-fact`); use that unless the team has deliberately chosen Orleans.

Choreography is C#-only. Read `references/csharp.md` for the code.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp); only the languages the project uses are installed.

## What a workflow is

A workflow is a business process written as data: a versioned graph of nodes, with edges between the named outlets of those nodes. The engine runs it. A run records the definition it was admitted with and every step it takes as a fact in its own journal, and it is rebuilt from that journal each time it is activated. That is why a run survives a restart, provided the journal is in durable storage.

| Node kind | What it does | Leaves through |
| --- | --- | --- |
| Trigger | The entry point. Exactly one per graph; its output is the trigger's payload | `next` |
| Action | Performs a named capability in your code, normally by sending a command | `next`, or `failed` |
| Decision | A capability in your code that picks one of the node's own outlets | the outlets you name, or `failed` |
| Wait | Waits for a signal or for time to pass | `resumed`, `cancelled` or `expired` (signal), `elapsed` (timer) |
| Approval | Waits for a person to approve or reject | `approved`, `rejected`, `expired` |
| ForEach | Fans out over a list, one branch per item, with bounded parallelism | `each` |
| Join | Gathers the branches of one ForEach: all, any or at least a number | `completed`, `partial` |

The graph never contains the work. An action or decision node names a capability and a version; a performer class in the service provides it. Only action and decision nodes are performed by your code; the engine handles the other kinds itself.

Each node carries a policy: how many attempts it gets, how long one attempt may take, the delay between attempts and how many times a branch may visit it. The default policy is a single attempt.

## Is a workflow the right shape

Use a workflow when the code is one of Cratis's own Orleans-based services and its process branches, waits for a person, an event or a deadline, or fans out over items. The table is for that engineering work only; an application always takes the facts, reactors and work-list path, whatever the shape of its process.

| The process is | Use |
| --- | --- |
| A straight chain of reactions, with no waiting | A reactor chain: `cratis-chronicle-react-to-fact` |
| A fixed set of steps that must all get done, with no decision, person or deadline in between | A job: `cratis-orleans-jobs` |
| One entity moving through its own lifecycle | A state machine: `cratis-orleans-jobs`, reference `csharp-state-machines.md` |
| A single call | The call |

A workflow costs a definition source, named capabilities and a journal. Do not pay that for a straight list of steps.

## Default path

The default is a Cratis service connected to Chronicle that keeps the journal in Chronicle: runs become events that can be read and audited, the engine maintains a run listing and an open-waits read model, and an appended event can start a run.

1. **Draw the graph.** Name every node, its kind and the outlets it can leave through. Give every signal wait and approval an expiry, and connect its `expired` outlet; a timer wait has a duration instead and leaves through `elapsed`. Connect `failed` wherever the process has an answer to a failure.
2. **Write one performer per capability.** A performer does one thing, normally sends one command, and reports an outcome. Make its effect safe to repeat (see the rules).
3. **Supply the definition.** A definition source says which workflows it owns and returns the active snapshot: workflow id, version, subject kind and graph. Performers and definition sources are discovered; you do not register them.
4. **Host the engine.** Switch workflows on in the Choreography host and add the Chronicle journal. Workflows are off by default.
5. **Trigger the run.** Declare the event that starts it, or start it from code. Give the trigger a deduplication key derived from the event or the business operation.
6. **Resume the run.** A person's decision resolves the approval wait on the run. A later fact resumes a signal wait when your code raises a signal with the run's correlation key.
7. **Follow it.** Read the run's snapshot for the authoritative status; use the run listing for screens.

Steps 1 to 3 and starting from code are in `references/csharp.md`. Step 4 with Chronicle, event triggers, schedules and signals are in `references/csharp-chronicle.md`.

**Alternative: no Chronicle.** The engine also keeps the journal in grain storage, one document per run. Use it when the service has no Chronicle, or for local work and tests with in-memory storage. Event triggers, schedules, signals and the run read models come from the Chronicle integration and are not available without it; runs are started from code and waits are resolved on the run.

## Rules that keep a run correct

- **A trigger is deduplicated.** The run id is derived from the workflow and the trigger's deduplication key, and a run lives in one scope. A repeated trigger with the same key in the same scope finds the existing run and starts nothing new. It must still pass admission against the current definition, so check the result every time. Derive the key from the event or the business operation; never from a random value or the current time.
- **A performer can run more than once.** The engine retries a failed attempt under the node's policy, and a restart can invoke a performer twice for one attempt. Every attempt of one node execution carries the same idempotency key. Deduplicate the external effect on the run's scope together with that key: this is the service's half of the guarantee. The key does not include the scope, so the same workflow and trigger key in two tenants give the same idempotency key; a receiver that deduplicates on the key alone drops the second tenant's effect.
- **Say so when the effect is unknown.** A performer that cannot tell whether its effect happened answers ambiguous. The node is not retried. Other work in the run carries on, and once nothing is in flight the run waits for reconciliation. A person can reconcile only a node in the root branch. An ambiguous node inside a ForEach branch cannot be reconciled, so the run stays in that state: never answer ambiguous inside a fan-out; report a failure there and let the `failed` path decide.
- **Subject kinds must match.** The trigger's subject kind must equal the definition's, or the run is not admitted. An admission that fails starts nothing and reports its rejections; check the result.
- **Each arrival is a visit.** There is no implicit merge. A node reached over two edges runs once per arrival, and the second arrival fails while the node allows one visit. Gather parallel paths with a ForEach and its Join; raise the visit limit only for an intended loop.
- **A ForEach needs exactly one Join and cannot be nested.** Each item must be an object with a unique, non-empty string `key`.
- **Data is small JSON.** Payloads, node outputs and signal payloads are JSON of at most 32 KiB. Pass identifiers and let the performer read the rest. Never put a secret in node configuration.
- **A running run keeps its definition.** Changing a workflow means returning a new version of the snapshot. Runs already admitted finish on the version they started with.
- **A signal is not remembered.** Raising a signal resolves the waits that are open and visible at that moment. A signal raised before its wait is visible resolves nothing. The number it returns counts the waits it found, not the runs that resumed; read the run's snapshot to confirm.
- **Tell the engine every scope.** A scope separates one tenant's runs from another's. After a full restart the engine only looks for waiting runs in scopes it knows, and it knows none by itself. On durable storage, name the single scope the service uses, or supply every tenant's scope; otherwise a waiting run in an untouched scope is never woken.

## Failure and undoing completed work

There is no rollback. Facts already recorded stay recorded.

- A node that fails for good leaves through `failed` when that outlet is connected, and the run continues from there. Two exceptions: an answer with an undeclared outlet or unusable output leaves through `fallback` first when that is connected, and a node reached more often than its visit limit is routed nowhere. Route `failed` to action nodes that undo the completed work, each sending one compensating command, or to an approval for a person to decide.
- A failure nothing handles fails the run when it happens in the root branch. Inside a ForEach branch it only ends that branch; the join counts it as a branch that did not succeed and leaves through `partial` when its mode is then not satisfied.
- An expired signal wait or approval leaves through `expired`. Treat it as a business outcome with its own path, not as an error.

## Anti-patterns

- Blocking, sleeping or keeping an in-memory timer in a reactor or a performer to wait for a deadline. Use a wait node.
- Modelling a wait as a job step that blocks.
- A performer that does several unrelated things. One capability, one effect, so a retry repeats only that effect.
- A deduplication key that differs between deliveries of the same trigger. Every redelivery then starts a new run.
- A performer whose effect is not safe to repeat.
- Leaving `expired` or `failed` unconnected where the business has an answer for that case.
- Reading the run listing to decide what a run does next. It can lag; the run's snapshot is authoritative.
- A performer that runs whatever a node's configuration names. Definitions are data; whoever can edit one could then run anything.

## Verify

1. Start a run on an in-memory host and poll its snapshot under a deadline until it reaches the expected status. Never sleep a fixed time.
2. Send the same trigger twice: one run, and each effect happens once.
3. Make a performer report a failure: once its attempts are used up the run takes the `failed` path you connected, or ends failed with the nodes behind it unreachable.
4. Let a signal wait or approval expire with a short expiry: the run takes the `expired` path. Let a timer wait run out: the run takes the `elapsed` path.
5. Against durable storage: start a run, restart the host while it waits, deliver the awaited signal or approval, and confirm one completed run and one external effect.

## Reference index

| Reference | Read when |
| --- | --- |
| `references/csharp.md` | Writing the graph, performers and definition source, hosting the engine, starting and following a run, resolving an approval, or testing a workflow |
| `references/csharp-chronicle.md` | Keeping the journal in Chronicle, starting a run from an event, a schedule or a state machine, resuming with a signal, or reading the run listing |
