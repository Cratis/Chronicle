<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/references/model-first.md -->
# Model-first delivery: Screenplay capabilities and limits

## Contents

- Skill order
- What a model cannot author or execute
- Record values and protection
- Workflow nodes
- Render, run and recover
- Specification assertions
- Organize and track the model

Read this when the Screenplay opt-in applies. A Screenplay model can author less than code-first delivery and Stage can render less than the model can say; check both limits before promising a slice, and deliver a slice that needs something listed here as unsupported code-first.

## Skill order

This file covers the Screenplay step. For the whole route (understand the business, shape the event model, capture it as a Screenplay, turn it into code, verify) and for which MCP server serves each step, read the `cratis-platform-build-application` (profile `cratis/application`) skill.

Use the Screenplay skills (profile `cratis/screenplay`) in this order. Open the workspace (`cratis-screenplay-onboard-workspace` skill). Declare commands, facts, constraints and views (`cratis-screenplay-declare-slice` skill; its language map lists every construct with the skill that teaches it). For interactive work, bind the gesture, form or read (`cratis-screenplay-model-interaction` skill). For system work, model the local reaction (`cratis-screenplay-model-automation` skill) or the boundary translation (`cratis-screenplay-model-translation` skill) without inventing a screen. Specify the outcome (`cratis-screenplay-specify-outcome` skill), obtain acceptance for the exact revision (`cratis-screenplay-accept-model` skill), then hand off the slice (`cratis-screenplay-handoff-slice` skill). For changes, revise and recheck (`cratis-screenplay-edit-workspace` skill) before seeking acceptance again. With separate authorization, render with Stage (`cratis-stage-render-slice` skill, profile `cratis/stage`) or implement by hand (`cratis-platform-deliver-slice` skill, profile `cratis/application`).

## What a model cannot author or execute

Deliver these code-first; do not approximate them in the model.

- **Computed tags.** A production carries literal tags only; a tag taken from the command, its logic, its result or a provider is code-first.
- **Scoped or value-keeping constraints.** A model states unique values and once-only facts per event source; scoping a constraint to an event source type, stream type or stream, and keeping every value a source claimed, are code-first.
- **Closing a stream.** Refusing later appends to a settled item or period is code-first.
- **Concurrency scopes.** A command's concurrency block does not bind for execution and cannot be combined with a protected read; a narrowed or widened guard, or a guard on the version a person saw, is code-first.
- **Protected reads beyond the simple case.** Once the application root opts in, a model's protected read guards a decision over a projection keyed by the event source and looked up by a required command input. A read over a reducer, a join, children, a named source or stream, or a composite key is refused, so a per-period or per-process limit is code-first.
- **A reaction that reads a view and records a fact.** Refused, and an attached body cannot read views either. Have the reaction invoke a command that reads the state and decides.
- **An explicit data subject on protected values.** In a model, the subject of a personal or subject-scoped secret value is the event source. Marking another property as the subject of a fact carrying such a value refuses binding, and a subject mark otherwise is report-only. Make the person the event source (a random ID, never a personal value), or deliver the explicit subject code-first.
- **Event migrations.** Stage renders initial event generations only; a slice that produces, projects or reduces an evolved event is refused at admission. Model the generation if wanted, but deliver the migration and its consumers code-first.

## Record values and protection

- A primitive-backed concept names one `Uuid`, `String`, `Int`, `Decimal`, `Bool`, `Date`, `DateTime` or `Time` value. Use names that distinguish equal-looking IDs with different owners.
- Mark personal data on the concept with `pii` and secrets such as credentials with `secret` (both when both apply; only the personal classification is then realized), and document why the classification applies. A secret's scope is the subject unless stated otherwise. Use `subject` to isolate the key per subject, `namespace` when subjects in one namespace share a key, or `global` when a key spans the installation.
- A secret belongs on the event: copying it into a read model warns. Show a flag that it is set or a masked form instead.
- A classification does not by itself establish lawful use or successful erasure.
- Screenplay `optional` permits absence on a fact, but rendering through Stage accepts only required event properties. Decide whether absence is a separate fact; never invent a value merely to pass the check, and do not change an agreed rule to get a render plan.

## Workflow nodes

This section and the next describe what the Screenplay and Stage tooling does with lifecycle constructs; they are not a recommended application design. For an application process, including waits, approvals and deadlines, model facts, reactions and a to-do list read model whose items the closing fact removes once projected, with each command rechecking current state. Use a state machine or workflow only when the owner has explicitly chosen the model's lifecycle constructs.

A workflow runs for one subject, identified by its read model's key. Each node leaves through named outlets; connect each outlet to the next node.

| Node | Use it to | Outlets |
| --- | --- | --- |
| Trigger | Start a run on a fact, a state machine entering a state, an interval or a time of day (optionally a weekday), or by hand | next |
| Action | Invoke a command or a system ability, with optional attempts, timeout and retry delay | next (accepted), refused (validation, authorization or constraint), failed (could not run or did not settle; retried up to its attempts); an ability can also leave by a declared outcome, or expired when it answers later |
| Decide | Branch on a condition over the subject's read model | exactly two named branches: the first when the condition holds |
| Wait | Wait for a fact about the subject, with optional expiry, or let a duration pass | resumed, expired |
| Approval | Suspend until a persona or policy decides, with optional expiry | approved, rejected, expired |
| Foreach | Run the following nodes once per item of a collection on the subject, optionally in parallel | each, completed |
| Join | Gather branches: all, any, or at least n | next |

An unconnected failed, refused, rejected or expired outlet fails the run; an unconnected positive outlet ends that branch. In a workflow specification, supply the outlet for an action, wait, approval or foreach; expect the run to complete, fail at a node or wait at a node. Assert commands invoked and, separately in state-machine specifications, workflows started.

## Render, run and recover

Passing source validation, a specification or a sandbox run does not prove a construct renders; confirm target support with a read-only render check.

- **Rendered and run:** state machines whose entries invoke a command or start a workflow; workflows of commands, waits for a fact or a duration, and event or state triggers.
- **Runs in the sandbox but does not render:** decisions, approvals, foreach, joins and ability calls from actions or state entries, subject to runtime admission. Stage also refuses to render an action that computes a value or invokes a command with more than its identifier, a guard on anything but a text, number or flag member of the followed read model, or a state-entry command whose other properties do not match that model by name and type.
- **Refused by the runtime:** schedule triggers, anything other than exactly one trigger per workflow, nested foreach, a foreach without exactly one join, a join without a foreach, and an edge with an invalid outlet. A lifecycle refusal in the sandbox does not block the rest of the model.
- **Command bodies:** Stage renders attached handler bodies written in C# only.
- **Durability:** the generated application journals workflow run facts in Chronicle, but keeps the index it uses to find active runs in memory by default. Retained Chronicle data alone does not resume runs. Verify a run survives a host restart before calling it durable; a passing render or sandbox run says nothing about recovery.
- Give the generated state machine one required text `Status` member on its read model with the state names as values. If the renderer cannot identify a single status member or the value matches no state, activation falls back to the initial state.

## Specification assertions

- **Events:** expect the complete new fact list, ordered unless `then events in any order` is declared. Omitting expectations does not check for absence; use `then no events` for accepted zero-append outcomes.
- **State and queries:** state assertions match the specified fields of one keyed instance. Query expectations match the exact row count, unordered; compare only named properties unless `exactly` is set.
- **Responses:** pair `then no events` with `then returns` on a response-only command. A scalar compares the whole value; a record compares a nonempty subset of named fields. Pin generated IDs with `for` and other generated values separately from request inputs. Missing fixtures fail execution if generation is reached.
- **Abilities:** `given <System>.<Ability>` can script returned fields, a declared outcome or a failure. Supply what the reached branch uses; the runner does not guess missing answers. Assert calls with `then invokes <System>.<Ability>` and stated inputs; lifecycle specs assert the ability without inputs.
- **Command calls:** a reaction specification with any command invocation expectations compares the complete call list, including refused calls; order matters unless any order is declared, and only listed input values are compared. A spec without invocation expectations leaves the calls unchecked.
- **Named cases:** use one typed parameter table to share the setup, action and assertions; each named case supplies the varying inputs or expected outcomes.

## Organize and track the model

- **Modules and features** — group slices by business area; declare which other modules or features each depends on.
- **Availability** — whether a module, feature, slice, command, query or screen exists at all for a tenant, user or system (a package, a gradual rollout); separate from authorization.
- **Slice status** — Not started, Draft, Analysis, Ready for implementation, In progress, Ready for review, Done, Blocked, Waiting for user interface.
- **Storylines** — a named path through the model (a user journey) to walk others through it.
- **Model checks** — opt-in completeness checks (field origins, query keys, unconsumed facts, commands no screen issues, unreachable screens, personas that gate nothing, reaction privilege, personal-data purposes) and references showing who produces or consumes a declaration and what a change affects.
- **Implementation mode** (Studio, per application) — Screenplay only (no code), Static code (rendered by Stage; a gap blocks the run), Static code + AI (an agent refines the rendered code), or AI only (not repeatable).
