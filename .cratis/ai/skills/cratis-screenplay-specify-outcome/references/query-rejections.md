<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/query-rejections.md -->
# Distinguish a refused read from an empty answer

Suppose the query is `TicketByCode`, declared with `by code TicketCode` and guarded by `authorize IsChef`. The concept `TicketCode` requires at least three characters, and the query returns an optional `TicketView`. Write each answer as its own specification:

```play excerpt
specification RejectingAShortCode
  given caller as Chef
  when query TicketByCode
    code = "T"
  then error "A ticket code has at least three characters"

specification FindingNoTicketForAValidCode
  given caller as Chef
  when query TicketByCode
    code = "T-404"
  then no result

specification DenyingAGuest
  given caller
    authenticated
    role "Guest"
  when query TicketByCode
    code = "T-100"
  then denied
```

- A validation case holds one query and one `then error`, with nothing else. Do not combine it with `then no result`, result rows or `then denied`.
- An accepted but empty lookup never satisfies `then error`.
- `then denied` matches only an authorization denial. Use a valid argument with it, so that validation cannot be what refused the call.
- If the query's effective gate needs a caller, supply a caller fixture even in the validation case (`PLAY0389`). A gate consisting solely of one `anonymous` policy does not require one.
- Without `when`, the same refusals can be written as a `then query` that has `arguments` and no `result`, followed by `then error` or `then denied`. Prefer `when query` because its intent is clearer.
