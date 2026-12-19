---
name: cratis-screenplay-model-automation
description: Use when a Screenplay model needs system-initiated work - a reaction to a local fact, a clock schedule or a host signal, a call to an external system's abilities, a process over time with waits, approvals, deadlines or retries (facts, reactions and a to-do list by default), or a deliberately modeled state machine or workflow. Not for importing external records or another application's public events (use cratis-screenplay-model-translation), and not for the decision a user's command makes (use cratis-screenplay-declare-slice).
license: LICENSE
compatibility: Requires the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/SKILL.md -->

# Model automation in Screenplay

## Contents

- How automation behaves
- Choose the mechanism
- Default path: react to a fact by invoking a command
- Capability catalog
- Work in Studio
- Check the model
- Runtime targets
- References

## How automation behaves

Automation is work the system starts. A reaction observes a fact or signal; it appends facts or delegates a decision. Direct productions run before invocations, each in authored order; separate reactions have no shared ordering guarantee. Expect redelivery and protect each effect. An invoked command still runs its authorization, validation and constraints.

A state machine tracks one entity per read-model key. Only a transition runs entry effects, not initialization. A workflow tracks durable work per subject key, one active run at a time. An unconnected negative outlet (`failed`, `refused`, `rejected`, `expired`) fails the run; a positive one ends the branch.

## Choose the mechanism

- Follow up on a local fact with a reaction, not a second user action. Use a clock reaction for a schedule or a typed trigger for an application signal only where the target admits it; use the extension contract for a provider signal.
- **Process over time** (waits, approvals, deadlines, retries, per-item work): default to facts, reactions and a [to-do list](references/to-do-lists.md). A fact opens an item, a reaction invokes a command that rechecks state, a closing fact removes it.
- **State machine or workflow:** only when the owner deliberately models one or a construct requires it: an `answers later` ability (workflow action only), a Stage Host ability call (workflow action or state entry), or iterating a collection (workflow `foreach`).
- Ask an external system via an ability. An operation records intent only. For external records or another application's public events, use `cratis-screenplay-model-translation` instead.

## Default path: react to a fact by invoking a command

Prefer a reaction that **invokes a command** over one that produces events directly. The command owns the decision, protects it with its rules and constraints, and makes redelivery harmless. Names are illustrative; use the application's own vocabulary.

1. Put the reaction in its own `slice Automation <Name>`, with one `when <Event>` trigger per fact it follows.
2. Select only the event values it needs, on the lines under the trigger. Address the triggering event's source with `$eventSourceId`.
3. `invokes <Command>` with every required input mapped. When the command is gated by `authorize`, declare `runs as system role "<Role>"` with exactly the roles its policy requires. The Arc reactor that realizes it carries the same roles in `[ExecuteCommandsAsSystem("<Role>")]` (Stage renders it; add it to a hand-written reactor); without it, a role gate denies the command.
4. Make repetition safe: give the command a constraint that refuses a duplicate, and handle only that refusal with `on refused by constraint <Name>` + `acknowledge`.
5. Test the normal handoff, duplicate refusal and acknowledgement separately, each at the right boundary: [handoff and refusal example](references/reaction-example.md). Check the target before relying on its commit or retry behavior.

## Capability catalog

Authoring, executable binding (ESM), reference execution and deployment admission are distinct. Authoring-only forms do not execute.

### Application root

- `reaction batches atomic`: one trigger occurrence's direct productions commit as one batch; each refusal branch's productions are another batch. From `screenplay init`; declared once, inherited by imports. It selects ESM v22, so check the target admits it. Without it productions settle per fact; recompiling never opts in. Limits: [reaction boundaries](references/reaction-boundaries.md#atomic-reaction-batches).
- `secret <Name>` + optional `description`: a named secret a system setting reads; the model never holds the value.

### Reaction

- `reaction <Name>`: declared in a `slice Automation <Name>`; needs at least one trigger.
- `description "<text>"` (on the reaction or under a trigger) and `documentation` with one fenced `markdown` block (assumptions, recovery ownership): authoring-only.
- `runs as system [role "<Role>" and role "<Role>"]`: once per reaction; invoked commands receive the declared system roles; user claims are unavailable in reference execution. Covers invocations only, not productions, `reads` or the caller recorded in history.
- `from <Source>` or `from <Source>.<Stream>`: observe only facts stored on that event source or stream. Unrouted facts never match. Only with `when <Event>` triggers.
- `where <condition>`: one guard for every trigger; the same condition grammar as command rules (`==`, `!=`, ordering, `contains`, `starts with`, `and`, `or`, parentheses). Each trigger must resolve every operand from its own declared scalar values; selecting them is optional.

### Triggers

A reaction may have several triggers; each is handled separately, in authored order.

- `when <Event>`: a declared or imported event is accepted.
- `when <Trigger>`: consume a typed application signal; compiler registrations alone are authoring-only.
- `when Startup` / `when Shutdown`: built-in empty host signals bound for reference scenarios, not a deployment hook by themselves.
- `when <System>.<Trigger>`: a trigger contributed by the extension the system names.
- `every <n> second|seconds|minute|minutes|hour|hours|day|days`: an interval counted from the Unix epoch.
- `at <HH:mm>`: daily at a UTC time; add `on <Weekday>` for weekly or `on day <n>` for monthly (not both).
- A trigger with nothing under it records intent only until effects or an implementation are attached.

### Under a trigger

- `<value>` lines: select event or trigger values by name (selection, not declaration). Escape a value named like a keyword with `@`, such as `@reads` or `@file`. Clock triggers carry no values.
- `invokes <Command>` + `<input> = <source>` lines: ask a command to decide. Map every required request input, never generated inputs. Authoring type-checks nested paths, but that does not guarantee target support. A list path never fans out; record a fact per item.
- `invokes <System>.<Ability>` + inputs + answer branches: model an external call with scripted reference answers; Stage refuses reaction ability calls (see Systems and abilities).
- `produces <Event>` + mappings: append a declared event. `for` takes a required scalar trigger value or nonblank text; omit only for an event trigger to reuse its source. `produces ... when` is the command form; a reaction narrows with `where`.
- Production `tag <tag>` lines: literal append metadata, before the payload mappings.
- `reads <View> [as <alias>] [by <value>]`: the state the follow-up depends on. `by` must name a value this trigger selects on its own line: unlike a `where` operand, an unselected one warns (`PLAY0442`), and a clock trigger takes no `by` (`PLAY0443`, error). Repeated reads of a view need distinct aliases that match no trigger value. Leave protected reads and their decision to the invoked command; aliases are not mapping values. Direct production or a body with `reads` does not bind. Composite key: a child `by` block (authoring-only).
- `file <path>` or a fenced C# block: an attached implementation, not an executable effect by itself. Use only on a standalone single event trigger, without declarative effects, decision reads or output route overrides. Stage rendering of bodies is C#-only.

### Values in reaction mappings

- Selected trigger values and literals.
- `$eventSourceId` (also `$eventContext.eventSourceId`): the triggering event's source; event triggers only, required scalar target.
- `$context.occurred`: occurrence time; supply `given clock` for deterministic scenarios.
- `$refusal.reason`, `$refusal.message`, `$refusal.constraint`: text values inside a refusal branch (`constraint` only under `by constraint`).
- `$result.<field>`, `$failure.reason`: inside an ability's `on returned` and `on failed` branches.

### Refusal branches

Written under an `invokes <Command>`; the first matching branch wins. Classification precedence is authorization, then constraint, then validation. A handled refusal stops that trigger's remaining invocations.

- `on refused`: validation or constraint refusals (never authorization).
- `on refused by validation` / `by authorization` / `by constraint` / `by constraint <Name>`: one refusal kind, or one named constraint.
- Branch body: `acknowledge` alone, or one or more `produces <Event>` with mappings and optional `for`.
- Not refusals: infrastructure failures, exceptions, unsupported outcomes, contract errors, concurrency conflicts. They stay visible for retry; there is no `by concurrency`.

### Application triggers

- `trigger <Name>` at the top level: declare an application signal; type each payload field for executable binding. A bare field name is authoring intent.
- Trigger `description` and `file <path>`: document the signal and navigate to its producer; neither arranges delivery.
- Authoring resolves events before declared triggers, then registry names. Binding resolves events, declared triggers and the supported built-ins. Do not name a trigger like a screen interaction kind.
- The host raises the trigger at runtime; a screen interaction can fire it with `raise <Trigger>` or observe it with `on <Trigger>` (see `cratis-screenplay-model-interaction`); a specification supplies it with `when trigger <Name>`.
- A tool embedding the compiler can register a trigger name (optional value shape) instead of declaring it. Registration is authoring-only and names no runtime producer; prefer a typed `trigger` declaration for executable signals. The API is SDK-specific: see the language reference of `cratis-screenplay-onboard-workspace`.

### Systems and abilities

- `system <Name>` + optional `description`: application-level external dependency; authoring-only without abilities or an extension.
- `ability <Name> [safe|idempotent|once]`: what the system can be asked. `once` is the default; the class decides retries when an attempt's outcome is unknown.
- `description` explains the ability; `<name> <Type>` defines an input (not `identifier` or `generated`).
- `returns` lists typed result fields; `outcome <Name>` with optional `description` names a payload-free business outcome.
- `implementation` with `hint` lines and optional source, or direct `file` or tagged fence: attach implementation intent/source.
- Ability invocations map each declared input once. A reaction can model and script one in the reference runner; use a workflow action or state entry for a Stage Host ability call, subject to backend admission.
- Answer branches in reactions: `on returned` (reads `$result.<field>`), `on failed` (reads `$failure.reason`), `on <Outcome>`; each says which events to append.
- `answers later`: delayed answer. Of the admitted forms, only a workflow action may invoke it: a reaction has no place to wait (error PLAY1010) and a state machine entry has no data to hold the answer (error PLAY1011). `expires after <n> <unit>` enables its `expired` outlet.
- Authoring-only: a `$trigger.<value>` ability mapping.
- Using an extension: `extension "<reference>"`; the system then declares no abilities, the contract supplies abilities and `<System>.<Trigger>` triggers. Run `cratis extension restore` (`--locked` in CI) and commit `screenplay.lock`.
- Extension settings: `setting <name> from secret <Secret>`, `setting <name> = <literal>` (non-secret only), `activation always` or `activation on demand [idle after <n> <unit>]`. Unmapped settings come from configuration `systems.<System>.<setting>`.

### State machines

- `statemachine <Name>` at the top level + optional `description`.
- `follows <ReadModel>`: the keyed read model whose key identifies one instance.
- `state <Name> [initial] [final]`: exactly one `initial`; a `final` state has no transitions.
- `on <Event> [when <condition>] -> <State>`: take the first transition across the machine for this event with a true post-event guard and a target listed under the current state. No match leaves state unchanged.
- `entering invokes <Command>` (no mappings): signal the command on entry. Reference specs compare names; the Host and renderer map key and same-name/type subject inputs.
- `entering invokes <System>.<Ability>` + input mappings from literals and the read model (not `answers later`).
- `entering starts <Workflow>`: start a run of the workflow.
- `entering` with a fenced body or `file`: a pure state-entry body; I/O goes through `entering invokes`. An unfulfilled requirement, never done; runs report it `unevaluated`.
- `specification` inside the machine (see Specification forms).

### Workflows

- `workflow <Name>` at the top level + optional `description`; `for <ReadModel>` names the subject whose key identifies a run.
- Edges: `-> <Node>` under a trigger, `<outlet> -> <Node>` under other nodes.
- `trigger [Name] on <Event>` / `when <StateMachine> enters <State>` / a reaction schedule form (`every`, `at` with `on <Weekday>` or `on day <n>`) / `manual`: what starts a run; several are allowed.
- `action <Name> invokes <Command> [attempts <n>] [timeout <n> <unit>] [retry after <n> <unit>]` (no mappings): outlets `next`, `failed`, `refused`. Only `failed` is retried. The Host uses the subject key and prefers item values over subject fields; rendering admits identifier-only actions.
- `action <Name> invokes <System>.<Ability>`: same retry/timeout options; map literals, subject fields or `<Node>.<field>` from an action that always ran earlier. Outlets: `next`, `failed`, named outcomes and delayed `expired`. Retries follow the effect class; a `once` ability stops for operator reconciliation instead of retrying (warning PLAY1015 for `attempts` above one): [external effects](references/external-effects.md).
- `decide <Name> when <condition>` + exactly two `"<label>" -> <Node>` lines: the first is taken when the subject condition holds.
- `wait <Name> for <Event> [expires after <n> <unit>]` (an event about the subject) or `wait <Name> for <n> <unit>`: outlets `resumed`, `expired`. Give every event wait and approval an expiry; without one the compiler warns.
- `approval <Name> by <Persona or Policy> [expires after <n> <unit>]`: outlets `approved`, `rejected`, `expired`.
- `foreach <Name> over <collection property> [parallel <n>]`: `each` once per item in order, then `completed`.
- `join <Name> all | any | at least <n>`: outlet `next`; `all` counts every incoming branch, per item when a `foreach` feeds it.
- Authoring-only: `compute` nodes, `approval ... via <System>.<Ability>`, and a `decide` that reads an ability or compute result.

### Specification forms for automation

- `given <Event>` / `when append <Event>` with `for`, values and optional `stream <Source>.<Stream>` or `no stream`: history, and the fact that sets reactions off.
- `given clock "<instant>"`: when everything in the scenario happens, including `$context.occurred`. With `when clock "<later instant>"`, every schedule due after the first and up to the second fires once, in time order. Use ISO 8601 with `Z` or an explicit offset. More than 10,000 due occurrences is unsupported.
- `when trigger <Trigger>` + values: explicitly fire an application or built-in signal.
- `when redelivered <Event> to <Reaction>`: deliver an existing given to that observer, then settle its cascade. Narrow by `for`, payload values, `stream` or `no stream`: exactly one definite match and no unknown candidates. Givens never fire reactions.
- `given generated <Command>.<property> = <value>`: pin a generated value for a reaction-invoked command, one line per invocation.
- `given <System>.<Ability> returns` + fields / `answers <Outcome>` / `fails "<reason>"`: script an ability's answer.
- `then <Event>`: assert new facts; after `when append`, exclude the appended trigger itself.
- `then no events`: success with no new facts, not a rejection assertion.
- `then invokes <Command or System.Ability>` + optional input values: assert the handoff. Command expectations match all invocations once any are stated, including refusals, and compare only stated values.
- `then events in any order`: compare exact counts without ordering, also for command invocation expectations.
- `then error ["<message>"]`: assert an unhandled validation or constraint rejection, optionally checking the message.
- `then denied`: assert authorization denial, not a validation or constraint error.
- State-machine specs: `then is <State>` checks state; `then starts <Workflow>` and `then invokes <Command or System.Ability>` check entry effects.
- Workflow specs: `when start <key>` starts a manual or scheduled run; `outcome <Node> <outlet>` chooses a simulated path.
- `then invokes <Command or System.Ability>`, `then waits at <Node>`, `then completes`, `then fails at <Node>`: assert the workflow trace or stopping point.

### Operations (authoring-only)

- `operation <Name>` in a slice: declare external intent with one `uses <System>`, typed inputs and optional `description`. Reference it from a command with `produces <Name>`.
- `produces operation <Name>`: inline declaration with `uses <System>` and `<input> <Type> = <source>`.
- `execute` / `compensate`: phases, at most one of each, each with optional `description` and one source: direct `file` or tagged fence, or `implementation` with ordered `hint` lines and optional `file` or fence. Do not mix direct and wrapped attachments.
- Phase `invokes <System>.<Ability>` + input mappings: describe a call, without answer branches.
- `given operation <Name> fails`, `then operation <Name>` + optional input assertions, `then compensated <Name>`: specify intent only; none execute. For live external work use a target-admitted ability or an implemented command.

## Work in Studio

In Studio, use **Add → Add Slice → Automation** in the feature header. On the trigger control, **Event** selects a fact, **Timer** describes a schedule, and **Custom** describes intent for generation. Use **Change trigger type**, **Edit trigger** or **Remove trigger** to revise it, and **Add refusal handling** on the command. Put narrow branches first.

In **State machines** or **Workflows**, use **Simulate** to choose events and guards or step through outlets. Board intent and simulation are not executable admission or live delivery.

## Check the model

Compile, then run the specifications:

```bash
screenplay <model-folder>
screenplay specs <model-folder> --format json
```

`screenplay` exits 0 clean, 1 on defects, 2 when it could not run. `screenplay specs [PATH] --format text|json` selects the report; `--filter <specification-address>` narrows it. Exit 0 means passed, 1 failed, 2 could not run, 3 unbound or unsupported. Inspect per-spec outcomes and plan issues.

## Runtime targets

- Reference specs settle own-slice observers in memory and discard foreign-command facts. Lifecycle specs compare effects without running commands. The CLI does not run attachments or call external providers.
- Before deployment check [Stage target admission](references/stage-subset.md) for the Host, executor, renderer and generated specs. For a native observer use `cratis-chronicle-react-to-fact`.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## References

- [Reaction boundaries](references/reaction-boundaries.md): whose authority, whose decision and what commits together.
- [Systems, abilities and external effects](references/external-effects.md): choosing the effect class and handling lost replies.
- [State machines and workflows](references/statemachines-and-workflows.md): examples, node semantics and specifications.

Read [provenance](references/provenance.md) when checking attribution.
