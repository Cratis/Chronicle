<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/eventual-consistency.md -->
# Eventual consistency: what a read can rely on after a write

## Contents

- The rule
- Choose by who reads next
- A screen
- A command that decides
- Backend code that reads its own append
- A reactor
- Passive read models
- Avoid

This is the single guide for "the write succeeded, what can the next read rely on". It is language-neutral;
the skill named in each row gives the form for your SDK.

## The rule

A command that succeeded and committed has its events stored. It does not mean any read model contains
them.

- A command executed inside another command's handler joins the outer command's transaction (Arc in C#)
  or batch (the Arc TypeScript backend) when it is eligible to share it. Its success then means the
  events it returned are staged, not stored: they are stored when the outer command succeeds and commits,
  and that commit can still fail. Only events the commands return are staged. An event a handler appends
  directly through the Chronicle client is stored at once and is not part of it.

- Projections, reducers and reactors are observers. Each one handles a stored event on its own, after the
  append, and there is no upper bound on the delay: a failed partition or a replay delays a view for as
  long as it lasts.
- A stored read model has no synchronous or "immediate" mode. A read model that includes the latest event
  is either computed when it is read (passive) or read after an explicit wait.
- Two stored read models are never guaranteed to reflect the same event at the same moment.
- A reactor and a projection that handle the same event run independently. Neither runs first.

## Choose by who reads next

| Who reads next | Default | Use instead when |
| --- | --- | --- |
| A screen | An observable query on the stored read model; the change is pushed when it lands | The gesture must show its result in the same frame: see A screen |
| The same screen, opening the item it just created | Return the identity from the command and bind an observable single-item query; no data is pending only until the item has first appeared | - |
| A following command that decides on that state | A decision read or a constraint | - |
| Backend code that appended through the Chronicle client | Wait for observer completion on the append result, check the outcome, then read | Almost every read needs the latest event: a passive read model |
| A reactor | The data of the event that triggered it | It needs state the event does not carry: a passive read model |

## A screen

- Submit the command once and render from the query. Do not insert the row into local state, and do not
  re-query when the command returns: a snapshot taken then can still be the old state.
- Make the query observable when the screen must follow changes, in particular changes its own commands
  cause (`cratis-arc-expose-query`). A report or a one-off read stays a snapshot.
- A screen that opens an item straight after creating it gets the identity from the command result and
  observes that one item. The item is pushed when the projection has handled the event. Read the result
  in this order:
  - Not ready: the query has not answered yet. Show loading. A source that has emitted nothing is not
    ready; it has not said "no data".
  - Denied or unsuccessful: show the failure. Never read it as pending.
  - Successful with no data: no row matches now. That is pending only while the screen has not yet seen
    the item it just created. Remember when it has appeared; no data after that means the item was removed
    or left the filter.
- When a screen needs several facts to agree, build one read model that carries them. Two queries on two
  read models can show different moments.
- Edge case: a drop, paste or canvas gesture that must show its result in the same frame. See
  `cratis-arc-react-bind-slice`, `references/typescript-instant-feedback.md`. A dialog that creates a
  record does not qualify.

## A command that decides

Reading a read model and then appending leaves a gap in which another writer can change the state the
decision rested on. A wait or a passive read does not close that gap. Use the protection that matches the
rule:

- A unique value or a create-once rule: a constraint (`cratis-chronicle-constrain-append`).
- A rule over state, such as "only an open order can be cancelled": a decision read
  (`cratis-chronicle-protect-decision`). That is a read the framework guards, so the append is refused when
  the state changed after the read.
- A read model handed to the command is a decision read only where the SDK guards it, as Arc in C# does
  with read protection on. Where it is a plain lookup (the Arc TypeScript backend, or C# with read
  protection off) it is a snapshot and guards nothing: use a guarded read or an explicit append scope.

## Backend code that reads its own append

For a job, an import or a test against a running Chronicle kernel that appends through the Chronicle
client and then reads a stored read model:

1. Append.
2. Check that the append succeeded. A rejected append has nothing to wait for, and its completion can
   report success.
3. Wait for observer completion on the append result, with a timeout.
4. Check the completion: it can report success, a timeout or failed observers, and in some clients a
   timeout rejects the call instead of returning a result, so handle both. Only on success have the
   observers the wait covers caught up for that append.
5. Read.

- An in-process test surface runs no observers, so there is nothing to wait for and the wait fails there.
  Assert through that test surface directly; use a kernel-backed test to check observer completion.

- The wait exists in the .NET, TypeScript, Go and Elixir clients. The Kotlin and Java clients have none:
  use an observable query or a passive read model.
- A timeout or a failed observer does not undo the append. The events are stored; do not repeat a
  non-idempotent write because the wait failed.
- An Arc command in C# has no option that waits for read models before it answers. The Arc TypeScript
  backend has one: a completion timeout set on the `withChronicle` registration, which applies to every
  command, or on one command written with `defineChronicleCommand`. A model-bound command has no
  setting of its own. A command whose wait fails reports an error although its events are stored. It
  waits on the command's last append only.
  Prefer the observable query in both.
- The wait is not limited to the read model you are about to read. The .NET client waits for the
  observers that handle the appended event types; the TypeScript and Elixir clients wait for the tail of
  the append without narrowing by event type, so an observer the read does not need can make the wait time
  out.
- Which observers the wait covers and how to read its result: `cratis-chronicle-inspect-observer` (where installed).

## A reactor

- Decide from the triggering event. It is the one fact the reactor is certain to have.
- A stored read model that the same event updates may or may not contain the event when the handler runs.
  When the reactor needs state, read a passive read model, or put the needed values on the event.
- A stored read model used as a to-do list only nominates candidates. The command the reactor issues
  checks the state again and refuses what is no longer due (Reactions in your language reference).
- Rules for effects and redelivery: `cratis-chronicle-react-to-fact`.

## Passive read models

A passive read model is not stored. Each read replays, from the start, the events that the read model
handles for the requested key within its declared scope, so the result reflects every such event stored
so far. It does not reflect events of other keys or outside that scope (`cratis-chronicle-project-view`).

Use it when:

- the instance is read by the key that is its event source, and
- its history is short enough to replay on every read.

Keep the read model stored when:

- it joins events from other event sources or uses a key other than the event source: a passive read by
  identity only sees the events of that one source;
- it backs a list, a search, paging or sorting;
- instances have long histories or are read often.

A passive read is still not a guard for a later append: see A command that decides.

## Avoid

- Sleeping, or polling with a fixed delay, after a command.
- Reading the stored read model in the same request that appended and trusting the result.
- Making a read model passive only to hide a slow or failing projection. Find out why it lags
  (`cratis-chronicle-inspect-observer` where installed).
- Checking a rule in a query on a stored read model and then sending the command.
- Building read-model state on the client to stand in for the server's.
