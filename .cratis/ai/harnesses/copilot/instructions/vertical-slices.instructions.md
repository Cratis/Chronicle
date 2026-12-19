---
applyTo: "**/*.cs, **/*.tsx, **/*.ts, **/*.kt, **/*.java, **/*.go, **/*.ex, **/*.exs"
profile: application
paths:
  - "**/*.cs"
  - "**/*.tsx"
  - "**/*.ts"
  - "**/*.kt"
  - "**/*.java"
  - "**/*.go"
  - "**/*.ex"
  - "**/*.exs"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/vertical-slices.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Vertical slices

Group by behavior, not by technical layer. Each slice has exactly one type:

- **State Change**: a command is accepted or refused. An accepted command appends events or, in an application that is not event sourced, writes through the application's store, and may change nothing when it repeats work already done. A refused command never applies the requested change.
- **State View**: events build a read model that queries expose.
- **Automation**: reacts to a committed event with a follow-up command or an outside call. Without events, trigger the side effect explicitly, and only after the command's write is confirmed committed: a store call that returned inside an open transaction is not yet committed. That is separate from the inline operations a command returns as part of its own write.
- **Translation**: turns input from outside our own facts into our facts.

Non-negotiables:

- **Layout.** `<Module>/<Feature>/<Slice>/` under one slice root: the source or package root, or the single artifact folder (such as `Features/`) an SDK's discovery and generator scan so the host stays outside it. Add no other wrapper or technical-layer folder; a single-capability application starts at `<Feature>/<Slice>/`. The namespace, package or module mirrors the path.
- **Renaming is a migration.** A namespace or package rename can change stored observer identities and Arc routes; never treat it as a plain file move.
- **One slice is one unit.** Its command, events, read model, reaction and screen live in its folder and ship with its specifications. Declare its backend artifacts in one `<Slice>` file unless the language needs a file per public type, so the slice reads and changes as one. Report a partly done slice as partial; never stub it.
- **One command per slice by default.** Give each command its own slice folder unless the model puts several commands in one state-change slice. On .NET, when command names are left out of Arc routes, a second HTTP-mapped command in the same namespace, counted after the skipped route segments, puts the type name back into the conventional route of each, which changes the URL of a command that had no name in it. Protocol-only commands do not count. An explicit route stays as written but still counts as a command in its namespace. Other backends route differently, so check the generated routes before adding a command.
- **Slices do not call each other.** Read another slice's published state or react to its fact; never invoke its handler or service. Compose through the command pipeline and propagate refusal.
- **Concepts stay home.** Keep a concept in its slice until another slice shares the meaning, then move it one level up (`cratis-fundamentals-name-value`).
- **Events have a home too.** Declare an event once, in the slice that owns the fact, which is not always the only slice that appends it. Other slices that append, project or react to it import it, never copy it. When no single slice owns the fact, move it to the feature root or another shared scope and keep its event type ID unchanged.
- **Screens connect through the feature.** A slice's screen never imports a sibling slice's screen. It takes what it needs as callback props, and the feature's composition page connects them (`cratis-arc-react-bind-slice`, `references/typescript-structure.md`).
- **Facts.** Append observed transitions, not repeated polls, to the history the fact belongs to. Guard a decision against concurrent writers, because a plain append does not protect what was read (`cratis-chronicle-protect-decision`). Keep confidential inputs out of causation.
- **Facts are not views.** Never append an event for a total, count or status label that existing facts and the clock already determine, such as overdue or past due: store the deadline, project the rest and compare at the query or screen. Record an expiry or status change as a fact only when the business treats it as a transition that changes rights or releases something, such as an expired invitation freeing its email address for reuse, and append it once, when the transition is decided. Record a fact once, either per item or as one event carrying the list, never both, and record the one decision that changed rather than a whole settings object. A refused command appends nothing unless the business must audit or react to the refusal. Keep the event source ID and the time it was recorded out of the payload; both travel with the event (`cratis-modeling-design-event-model`).
- **Projections fold; reactors act.** A projection has no effects, because rebuilds replay it. A reactor reads state through read models and acts by returning commands or events or by an outside call, never by reading or appending to the event log itself.
- **Backend before frontend.** Build the backend contract and its specifications first, then generate the client and build the screen from it.
- **Do not edit generated artifacts except Stage scaffold.** Change the owning contract or `.play` model and regenerate to avoid drift in slices and other generated outputs. Put hand-written extensions in `Customizations/`, outside Stage's render plan.
- **Edit Stage scaffold only when necessary**, such as adding a frontend dependency to `package.json`. Check for drift and preserve local edits before applying a full re-render, because full plans include scaffold files (`cratis-stage-render-slice`).
- **Specify each slice at its own boundary**, by slice type (`cratis-specifications-exercise-backend`). Place specifications as the language's spec rule says, never as test sources in an application project without test dependencies, which breaks its build.

Rules load by file pattern: apply `reactors` to any file that declares a reactor, whatever its name.

`cratis-platform-deliver-slice` delivers one slice, `cratis-platform-diagnose-slice` finds why one fails and `cratis-application-growth` reshapes modules as the application grows.
