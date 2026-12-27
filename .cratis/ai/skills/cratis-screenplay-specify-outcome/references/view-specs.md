<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/view-specs.md -->
# View specifications

## Contents

- Given events, then read model
- Caller-sourced query keys
- Identity details

## Given events, then read model

A `StateView` needs no `when`: write the events as `given` lines in the order they happened and assert `then readmodel`. Nothing runs a command and any number of events can be given.

```play excerpt
specification SeatsLeftAfterTwoBookings
  given WorkshopScheduled
    for "11111111-1111-4111-8111-111111111111"
    title = "Pottery basics"
    seats = 12
  given SeatBooked
    for "11111111-1111-4111-8111-111111111111"
    attendee = "Robin"
  given SeatBooked
    for "11111111-1111-4111-8111-111111111111"
    attendee = "Sam"
  then readmodel SeatsLeft
    id = "11111111-1111-4111-8111-111111111111"
    available = 10
```

To assert what a caller gets back, keep the `given` events and add `when query` with `then result` (the query's arguments are the lines under `when query`). Every expected row states the read model's key property, even when the point is another value (`PLAY0351`). Use `when append` only when the point is one particular event on top of the history, as below. A specification has at most one `when`, so a sequence of events belongs in `given`.

For a projection text template, give `firstName = "Ada"` and `lastName = "Lovelace"` on the event and assert `fullName = "Ada Lovelace"` under `then readmodel`. To prove `set once`, follow the first fact with another for the same row that supplies different text, and assert that the first value remains.

## Caller-sourced query keys

A query part declared `by <part> <Type> from $identity.id` or `from $identity.userName` (ESM v83) is filled from the caller. Specify it with `given caller`:

```play excerpt
specification ReadingMyOwnProfile
  given caller
    authenticated
    userName "alice"
  given ProfileSaved
    for "11111111-1111-4111-8111-111111111111"
    owner = "alice"
  when query GetMyProfile
  then result
    owner = "alice"
```

- `userName "<name>"` under `given caller` supplies the user name. It is distinct from `id` and from claims. A part from `$identity.id` reads the caller's `id`.
- Leave the part out of the query arguments; supplying it is `PLAY0468`.
- Without a matching caller value the query answers `Unauthorized`: assert `then denied` for that caller. A missing `given caller` is `PLAY0389`.
- Graph specifications carry `given caller` and `then denied` too; see [graph steps](graph-steps.md#graph-query-authorization).

## Identity details

A `given caller` `claim` feeds a claim-sourced `identity` detail (`$identity.<detail>` in an event mapping, ESM v81). A missing claim leaves an optional event property absent and rejects a required one. The reference evaluator never runs code or `file` details; such a mapping is unsupported unless a .NET host supplies the trusted resolved value on `SemanticExecutionRequest.IdentityDetails` (never filled from command input). A detail never decides access, so specify access with a policy and caller claims.

`given identity` sets the audit values that `$identity.id|name|userName` and `$context.causedBy.*` mappings read; it is not a caller. See [audit identity](audit-identity.md).
