---
id: 0039-scheduled-appends
title: Let the kernel append an event at a due time, replaceable and cancellable by key
status: proposed
stage: none
class: architecture
reversibility: moderate
proposed: 2026-12-12
applies-to:
  - Source/Kernel/Core/ScheduledAppends/**
  - Source/Kernel/Storage/ScheduledAppends/**
  - Source/Clients/DotNET/EventSequences/**
  - Documentation/event-sequences/**
---

<!-- markdownlint-disable-next-line MD025 -->
# Let the kernel append an event at a due time, replaceable and cancellable by key

Proposed on 2026-12-12. It is accepted when the pull request that introduces it is approved.

## Context

Time is an input to a domain, not something that happens inside it. A trial that ends, a grace period that lapses or a
contract that expires is a fact the domain needs recorded when the moment comes, and today every application builds its own
timer to do it: a process that polls a read model, or an external cron calling a command. Each of them has to be made durable,
idempotent and safe to run on several instances, and each client language rebuilds it.

Chronicle already owns what such a timer needs: a durable store, Orleans reminders, an idempotent append and a kernel that
survives restarts. `Occurrences` deliver application work durably, but outside the event log and by way of a client handler. A
fact that is known when it is scheduled does not need a client in the loop.

## Decision

1. **A scheduled append is a stored intent, never a future event.** `ScheduleAppend` stores the event, its event source, stream and
   the due instant. Nothing enters the event sequence, takes a sequence number or reaches an observer until it is due, so the log
   keeps recording only what has happened.
2. **A schedule is identified by a caller-chosen key, unique in an event sequence.** Scheduling a key that is pending replaces it
   (the revision increases); scheduling the same content again is a no-op. `CancelScheduledAppend` cancels a pending schedule by key.
   Scheduling a key whose earlier schedule has been delivered, cancelled or has failed starts a new one: the key names the
   intent, and each revision is a separate delivery.
3. **The kernel delivers it.** One grain per event store and namespace (`IScheduledAppends`) holds the delivery. An Orleans
   reminder keeps it durable: it exists while anything is pending, so a restart or a moved activation resumes. While the grain is
   active a grain timer fires at the next due instant, so delivery is not limited to the reminder's one-minute granularity.
4. **Delivery is exactly-once in effect.** The grain appends with an idempotency key made of the schedule key and revision, then
   records the sequence number it got. A delivery that repeats after a crash finds the key already appended and records that.
   The append runs with the identity that scheduled it, a causation entry naming the schedule, and `occurred` set to the due
   instant unless the caller set one.
5. **A cancel and a delivery cannot both win.** Both are compare-and-set transitions out of `Pending` in storage. Whichever
   commits first decides; a cancel that loses reports that the schedule was delivered or is being delivered.
6. **A failed delivery retries, then stops visibly.** A refused append (a constraint, an unknown event type, a closed stream)
   is retried with backoff up to a limit and then recorded as `Failed` with the last error, where it can be read. Scheduling the
   same key again replaces a failed schedule, which is how it is retried.
7. **Storage is part of every provider.** In-memory, MongoDB and SQL implement `IScheduledAppendsStorage` per namespace.
   Delivered and cancelled entries are kept for a retention period (default 30 days) and then purged.
8. **The wire surface is generated from Core**, as the rest of it: commands `ScheduleAppend` and `CancelScheduledAppend`, queries
   `GetScheduledAppend` and `GetScheduledAppends`, in the `EventSequences` service. Every client adds `schedule_append` and
   `cancel_scheduled_append` to its event sequence; the testing support delivers due schedules when its clock advances.

## Consequences

- An application records "this ends at T" once and writes no timer, poller or cron job.
- The delivered event carries what was known at scheduling time. A domain that needs the state at the due time to decide keeps
  using an occurrence and a command; scheduled append is for facts that do not depend on it.
- Delivery can be late by the retry backoff or an outage, never lost and never doubled.
- A new storage table or collection per provider and a new grain; the grain contract is new, so it breaks no cross-version call.
