<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/boundary-scenarios.md -->
# Specify projection ordering and date boundaries

## Child before parent

A scoped projection can defer a child fact until its parent exists. The reference evaluator retries pending child facts in arrival order, preserving the original payload, event-source context and resolved parent key. A newly applied child can release a pending grandchild. Pending children survive the transition from `given` history to the action. A parent that never arrives leaves its child absent; an ambiguous parent does not pick an arbitrary instance.

Suppose `TrailView` is created by `TrailOpened` and has `markers` children identified by `markerNumber`. `MarkerPlaced` uses its `trailId` payload as the parent key. Put the projection and these specifications in the same slice:

```play excerpt
example Junction : MarkerPlaced
  trailId = "ridge"
  markerNumber = 1
  distance = 120

example Ridge : TrailOpened
  trailId = "ridge"

example RidgeWithJunction : TrailView
  trailId = "ridge"
  markers
    item
      markerNumber = 1
      distance = 120

specification ApplyingAChildWhenItsParentArrives
  given Junction
  when append Ridge
  then readmodel RidgeWithJunction

specification ReplayingChildBeforeParent
  given Junction
  given Ridge
  then readmodel RidgeWithJunction

specification ApplyingAChildToAnExistingParent
  given Ridge
  when append Junction
  then readmodel RidgeWithJunction

specification NotCreatingAMissingParent
  given Junction
  then no readmodel TrailView for "ridge"
```

When an arrival order or cross-source routing matters in production, also exercise Chronicle replay in a backend specification; the reference run proves the modeled projection, not runtime delivery.

## Date and DateTime comparisons

`Date` compares calendar dates. Command comparisons on `DateTime` compare UTC instants at tick precision (seven fractional digits), not string order. For a `require end >= start` rule on `ReserveSlot`, cover these pairs:

| `start` | `end` | Expected decision |
| --- | --- | --- |
| `2026-10-05T10:00:00+02:00` | `2026-10-05T08:00:00Z` | Accepted: different offsets, same instant |
| `2026-10-05T08:00:00Z` | `2026-10-05T09:00:00Z` | Accepted: increasing interval |
| `2026-10-05T08:00:00.0000000Z` | `2026-10-05T08:00:00.0000001Z` | Accepted: one tick later |
| `2026-10-05T08:00:00.0000001Z` | `2026-10-05T08:00:00.0000000Z` | Rejected: inverted by one tick |

For strict `end > start`, equality must reject and a one-tick increase must pass. Table-drive cases with the same outcome shape; write separate success and refusal specifications. A `then` event expectation still compares the bound value text ordinally: use the same offset as the produced value, not another spelling of the same instant.

An offset-less participating `DateTime` supplied as raw command input must yield a Validation rejection before command rules, even if the comparison would short-circuit. Prove that at the backend input boundary. A typed `.play` fixture rejects the invalid literal during binding, so `then error` there cannot prove the runtime rejection. A clock fixture cannot supply the missing offset.

## Clock offsets and interval constraints

For `require startsAt >= now + minimumNotice minutes`, pin `given clock` and write one success at the edge and one refusal a second earlier.

```play excerpt
specification AtTheNoticeEdge
  given clock "2026-03-10T12:00:00Z"
  when Schedule
    id = "n"
    startsAt = "2026-03-10T12:30:00Z"
    minimumNotice = 30
  then AppointmentScheduled
    for "n"
```

For `no overlap`, give each competing `given` its own `for` identity (one event source per booking), then cover: an overlapping booking refused with `then error "<message>"`; a booking touching an edge accepted (intervals are half-open); a booking inside and just outside a buffer (`buffer after 15 minutes` refuses a start 10 minutes after the end and accepts 15); rescheduling a booking onto its own old slot, appending for the same `for`, accepted; and a booking accepted after `given <ReleaseEvent>` frees the slot. Compare produced `DateTime` values with the same offset spelling as the fixture.
