<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/stream-id-rules.md -->
# Stream-id literals, composite ids and reserved names

Choose an explicit identifier before the first attempt when a caller must find the same history after a lost reply. Choose a generated identifier only when every accepted operation should start a new identity; it never deduplicates a retry.

## Literals

- A scalar keyed stream needs `streamId = <value>`; a composite stream needs the named part block. Neither form substitutes for the other, and an unkeyed stream accepts neither. A production override can change the route but cannot clear it with `no stream`.
- Text must be nonempty, well-formed Unicode NFC. Invalid text is refused, never normalized. Whitespace is accepted.
- Double-mode integer literals must stay within ±9007199254740991. Exact-mode authoring checks integrality without that formatter bound; Exact source documents do not bind to an executable model.
- Map a stream id from a literal or a direct required, non-generated scalar command property of the declared nominal type. Property paths can author, but executable binding refuses them (`PLAY0268`). A destination type that does not match the source identifier is `PLAY0504`.

## Composite ids

- Declare at least two named scalar parts. Every route and specification maps every part by name; mapping order is free, and the stored id follows declaration order.
- The stored form joins formatted parts with `|`, escaping `%` as `%25` and `|` as `%7C`. UUIDs are lowercase and hyphenated, and integers use invariant decimal. Decode by splitting first, then unescape each part once; never split older hand-joined text by guesswork.
- Uniqueness holds within one declared schema only. A scalar `"a|b"` can equal the composite of `"a"` and `"b"`.
- Changing the parts of a stream that already has stored events needs a new stream identity or a data migration.
- Rename a part with `propose-rename` through `cratis-screenplay-edit-workspace`. It rewrites the declaration and every `part = ...` mapping together and refuses a name that collides with another part. Do not hand-write a `propose-ast` batch for it.

## Reserved names

- A stored stream name of exactly `All`, or a stored source name of exactly `Default`, is refused (`PLAY0802`), whether it comes from the name or an `id` pin. `all`, `ALL` and a stream named `Default` are valid.
- To move off a stream stored as `All`, rename it with `propose-rename` and do not keep `id "All"`; the pin keeps the reserved name and is still refused. Chronicle cannot tell old events stored under `All` from source-only appends, so read that history as source-only. Moving it to the new stream name is an explicit Chronicle data migration, not a rename pin.
- Before renaming any other source or stream that has stored events, add `id "<OldName>"` with a typed edit so the stored identity is preserved.
- Stage additionally refuses (`STAGE-ESM-036`) a production's unkeyed override under a keyed command route, and a production override with the literal stream id `"Default"`. The latter is Arc's unset-id sentinel, not a stored source name or a stream name. Choose a key that isn't the sentinel, or leave the unsupported routing shape to explicit target implementation. Reference execution alone does not prove either shape renders.

## Specification routes

- Use `stream <Source>.<Stream>` on `given` and `when append` with a concrete `for` literal of the source identifier type and literal keys when keyed. Declare the source's identifier type rather than relying on inference across producers.
- On `then`, the same route asserts its stored source, stream and id; `for` is optional with a named route. `no stream` asserts an unrouted fact. Omitting both `stream` and `no stream` leaves routing unspecified.
- Event examples can supply a named route or `no stream`. A step inherits it unless it replaces the entire route; `for` is independent. An effective `no stream` is invalid on `given` and `when append`. Redelivery locators use the route to select a fact; use `no stream` to select only an unrouted fact.
- The reference runner can execute routed `when append`; direct-append specifications are not rendered by Stage (`STAGE-ESM-011`). For target-generated specs, drive the command and assert the route on `then` instead where it exercises the same behavior.
