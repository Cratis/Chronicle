---
id: 0040-schedule-appends-atomically-with-an-append
title: Let an append carry scheduled appends that commit with it or not at all
status: proposed
stage: none
class: architecture
reversibility: moderate
proposed: 2026-12-14
applies-to:
  - Source/Kernel/Core/Sequences/AppendMany.cs
  - Source/Kernel/Core/EventSequences/**
  - Source/Kernel/Storage/**
  - Source/Clients/**
  - Documentation/event-sequences/**
---

<!-- markdownlint-disable-next-line MD025 -->
# Let an append carry scheduled appends that commit with it or not at all

Proposed on 2026-12-14. It is accepted when the pull request that introduces it is approved.

## Context

[Decision 0039](0039-scheduled-appends.md) lets the kernel append an event at a due time. It is a separate call from the
append that makes the schedule necessary. A command that records `TrialGranted` and schedules `TrialExpired` therefore makes two
kernel calls, and either order has a failure: schedule first and a refused append leaves a schedule for a trial that never
started or replaces the end of one that did; append first and a crash leaves a trial that never ends.

Application frameworks (Arc) let a command handler return the events to append. A handler that also returns what to schedule
makes the command one unit, but only if the kernel commits them together.

## Decision

1. **An append may carry scheduled appends.** `AppendMany` takes an optional list of schedules, each the same intent
   `ScheduleAppend` takes: key, due, event source, event type and content. A single-event append is an `AppendMany` of one.
2. **They commit together or not at all.** The kernel validates the events and the schedules first. If the append is refused
   (a constraint, a concurrency violation, a closed stream, an unknown event type) nothing is scheduled; if a schedule is
   refused (protected data, an invalid key or due time) nothing is appended. A schedule that replaces a pending key does so in
   the same commit as the append.
3. **Storage commits them in one transaction**, as it does for an effect receipt: MongoDB in the append's session, SQL in the
   append's transaction, in-memory under the same lock. A provider that cannot do this refuses the request instead of
   committing the parts separately.
4. **The result says what happened to each part**: the appended events as before and a `ScheduleResult` per schedule (scheduled,
   already scheduled, delivering). `delivering` is a refusal of the whole append, because the key cannot be replaced right now.
5. **It is a capability**, `append-with-schedules`, so a client against an older kernel refuses before sending anything and
   never falls back to two calls.
6. **Arc maps a handler's return value onto it.** The events and the scheduled appends a handler returns are sent in one
   request. The standalone `ScheduleAppend` and `CancelScheduledAppend` stay for scheduling outside a command.

## Consequences

- A command that records a fact and the time it ends is one transaction, in every client language.
- Cancelling in the same unit is not part of this decision: a handler that must cancel uses `CancelScheduledAppend`, and a later
  decision can add cancels to the append.
- The `AppendMany` contract gains an optional field and its grain contract a parameter, which is allowed in a minor with the
  stop-start deploy note of [decision 0037](0037-kernel-grain-contracts-may-change-in-a-minor-with-a-stop-start-deploy.md).
- Every storage provider and client carries the same shape, and the in-memory test kernels deliver the schedule when their
  clock reaches it.
