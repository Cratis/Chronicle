---
name: cratis-event-model-diagram
description: Use when drawing or updating a Mermaid eventmodeling diagram to match an already-decided Cratis model or code flow. Not for designing slices and their behavior (use cratis-modeling-design-event-model).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-event-model-diagram/SKILL.md -->

# Event model diagrams

Render an already-decided event model as a Mermaid `eventmodeling` diagram that
lives beside the code and is updated in the same change. If the event vocabulary
or the stream boundaries are not yet decided, model first; this skill draws a
chosen model, it does not choose one.

## Source authority

Diagrams use **Mermaid's native `eventmodeling` diagram type** (Mermaid v11.15
and later). If the renderer does not recognize the diagram type, use a Mermaid renderer that supports it before changing the diagram. The grammar is owned by Mermaid, and
<https://mermaid.js.org/syntax/eventmodeling.html> is the authority whenever this
file and Mermaid disagree.

## What an event model is

It arranges a module's commands, events, read models, and automations on a
left-to-right business-flow timeline, answering *"what happens in this module,
and in what order?"*.

One file per module or feature, alongside the code, with the diagram in a fenced
`mermaid` block. A system-overview file at the source root shows only
cross-module flows.

Use the [frame patterns](references/frame-patterns.md) for compact syntax, read-only or repeated consumers, automation, translations, and fan-in.

## The command rules table

Mermaid's eventmodeling grammar has no shape for validation or guards. After the
diagram, add a `## Command rules` section: a table with **Command**, **Rules**,
and **Emits / result**, summarizing validator, value-invariant, provider,
concurrency, and authorization rules plus no-op and diff behavior, in human
language. Include commands that emit no event.

## Process

1. **Discover** the behaviors by scanning the module for the artifacts that
   define them: command decisions, queries and their read models, local reactions or schedules,
   and mappings between outside and local facts or private facts and public contracts. **Choose the accepted model when** it covers the scope: draw its `StateChange`,
   `StateView`, `Automation` and `Translate` slices. Otherwise use the code for
   a code-first repository. If the repository opted in to Screenplay and the model
   is missing or unaccepted, settle that gap with the model owner before drawing. Report code that
   disagrees with the model as drift, separately; do not add unmodeled behavior
   to the diagram. Use the exact type names.
2. **Order** frames by domain causality — what must happen before what. Put state
   views after the events they project from. Use `rf` when breaking an inferred connection for an independent flow or explicit branch, not between consecutively produced events.
3. **Write** the diagram and the command-rules table.
4. **Verify** it renders without a syntax-error banner, then reconcile it against
   the authority chosen in step 1 (the model's slices, or the code's markers):
   every behavior appears, classified by the type the authority gives it. A clean
   render proves valid Mermaid, not completeness — close the gaps against the
   authority, never from memory. List model/code drift in the report instead of
   resolving it in the diagram. When the code is the authority, also find what changed since
   the diagram was last updated: the last commit touching the diagram file is the baseline; list
   the behavior commits in the module's folders since then
   (`git log --reverse <baseline>..HEAD -- <module folders>`), oldest first, and check each against
   the diagram. When an accepted model is the authority, report code that disagrees with it through
   the `cratis-screenplay-handoff-slice` skill (in `cratis/screenplay`) for hand-written changes, not in the diagram.

## Verify

- The diagram renders with no syntax-error banner.
- Every behavior in the module appears, with the type its authority (the accepted `.play` slice, otherwise the code) gives it; drift is reported separately.
- Every event frame uses the exact event type name from the source.
- Independent flows start with `rf`; sibling events within a flow do not.
- A passive read model has no user interaction to draw; omit the consumer `ui` frame.
- The command-rules table covers every command, including those that emit
  nothing.
- Cross-module flows are reflected in all three places.
