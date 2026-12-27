<!-- cratis-ai-managed: skills/cratis-code-review/references/python.md -->
# Python review checklist

Consume authorized `ruff check`, `ruff format --check`, `mypy`, `pytest` and (with `cratis_arc_mongodb`) `read_model_writes` results for the changed packages; report any that is missing. Names are illustrative.

- **Arc commands:** one `@command` per decision with `handle`; field rules as Pydantic constraints and state rules in `validate`, not in `handle`. Reject with `Result.failure(ValidationResult.error(...))`, never by raising. A handler that returns events must not also append them.
- **Authorization and tenancy:** every command and query has a declared access rule (or an explicit `allow_anonymous`) and `require_authentication_by_default` is set in production. A tenant chosen from a header, query value or host is checked against the caller in a policy; observable subscriptions are authorized too. Forwarded identity headers are trusted only behind ingress that strips them.
- **Chronicle:** an append result is inspected (`raise_if_failed()` or the violation fields), a decision protected by a `ConcurrencyScope` read before the state, retried appends use `append_once` with a key generated once, reactor effects are idempotent, and reducers are pure. Events carry stable event-source ids and no personal data.
- **Async:** no blocking call, `time.sleep` or `asyncio.run` on an async path; tasks are owned and cancelled on shutdown; no `except Exception: pass`; `CancelledError` is re-raised.
- **Types and wire:** public signatures annotated, domain identities as concepts, no mutable defaults, no hand edits to generated proxies or stubs, no `float` for exact amounts.
- **Packaging:** dependency bounds a consumer can resolve, no unmerged commit pins in published metadata, a deliberate `__all__`.
- **Tests:** `Scenario` and `CommandScenario` drive the real pipeline; refusals assert their kind and that nothing was appended; reactors, reducers and projections are reported unproven when only fakes ran.
