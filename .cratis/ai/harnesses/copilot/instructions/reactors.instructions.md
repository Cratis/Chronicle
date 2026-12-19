---
applyTo: "**/*Reactor.cs,**/Reactors/**/*.cs,**/*Reactor.ts,**/*Reactor.kt,**/*Reactor.java,**/*reactor.go,**/*reactor.ex"
paths:
  - "**/*Reactor.cs"
  - "**/Reactors/**/*.cs"
  - "**/*Reactor.ts"
  - "**/*Reactor.kt"
  - "**/*Reactor.java"
  - "**/*reactor.go"
  - "**/*reactor.ex"
profile: application
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/reactors.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Reactors

`cratis-chronicle-react-to-fact` teaches reactors per SDK; `cratis-chronicle-inspect-observer` diagnoses failed partitions and stops before any repair. Run an authorized retry or replay through `cratis-chronicle-cli-operations`, and only after diagnosis, because either can repeat a reactor's effects.

- Give every reactor an explicit, stable ID; the default comes from the type name, so a rename or move makes a new reactor that reruns all history.
- Start a new effect-producing reactor at the tail, or have it ignore older facts; its first catch-up is not a replay, so replay exclusion does not stop it.
- Exclude effect-producing handlers from replay, and still make every effect idempotent: exclusion does not stop retries or redelivery. Key each external call by the stable delivery identity plus an effect name, never an attempt number, for the receiver to deduplicate.
- Return follow-up events or commands instead of appending to the event log yourself, so they belong to the delivery. Derive them from the event and stable state, never a fresh ID or the clock, so a redelivery produces the same output.
- Never swallow a failed effect; let it fail the partition so it retries visibly. Do not throw to reject malformed or refused input: record a failure fact, because a failed partition stalls every later event for that event source, and once its retries are used up on the same event it is quarantined: automatic retries stop. It moves on through an authorized manual retry, which is still accepted but keeps the spent budget, by clearing that partition's quarantine, or, on a replayable reactor, by a successful replay that covers the failed event. Other event sources can keep flowing while the observer stays active. A batch handler that throws fails every partition in the batch, so report the failure for the affected partition when the rest can succeed. Failed partitions quarantine the observer as a whole only when a kernel failure threshold is enabled and reached, and both thresholds are off by default; a reactor partition whose latest failure is a timeout does not count toward them; the observer can still be quarantined for other reasons, such as a catch-up that cannot start.
- A handler may await the work of the delivery it is handling, but must not hold that delivery open for a future business fact, an approval or a deadline. Handle a later fact in its own handler; for a deadline, an approval or any process that pauses, keep a work-list item open and continue in the reactor for the fact that ends the wait (`cratis-chronicle-react-to-fact`, "Multi-step processes"). Never sleep, block or keep an in-memory timer to wait for one: a handler that does not answer in time times out. Live delivery records that as a failed partition; catch-up and replay can run the timed-out step again first, so the handler may run more than once before the failure is recorded. Once it is recorded, automatic recovery retries only while that partition has retries left, and an in-memory timer is lost on restart.
- Keep reactors stateless and shared dependencies thread-safe; partitions can run concurrently.
- Never assume a projection or reducer has handled the event the reactor is handling: every observer advances on its own, so a stored read model may not include that event yet. Decide from the event itself or on-demand state (`cratis-platform-deliver-slice`, `references/eventual-consistency.md`).
- Do not delete, revoke, bill or notify because a stored read model lacks something: it lags the log and reads empty while rebuilding, so decide from the events or on-demand state. Cap the subjects one unattended pass may act on and refuse an implausible count, so one bad input cannot sweep everything.
- Guard against reacting to what the reactor itself produced, or one input loops.
- Commands a reactor returns run without the caller's identity and run again on redelivery: make them idempotent, and when they need authorization run them as a system identity holding only the roles they need (`cratis-arc-authorize-request`).
- When a failure is recorded, move the workflow to a visible outcome at once, owned by one consumer (the existing state machine if any); a watchdog covers missing signals, not known failures. Correlate by attempt ID so a late failure from an earlier attempt cannot overturn the current one, and keep secrets out of public failure reasons.
