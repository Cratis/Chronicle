<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/python.md -->
# Python: protect a decision

The client has no aggregate roots, unit of work or transactions. Protect a decision with a concurrency scope on the append:

1. Read the tail of the event source with `get_tail_sequence_number(event_source_id=...)` first.
2. Read the state the decision needs by folding `event_log.get_for_event_source_id(..., event_types=...)` with the same event types as the scope. Do not decide from `store.read_models.get_instance_by_key`: a materialized read model is served from its sink, which can lag behind the tail you read, so the tail guard would accept an append that ignored an earlier event.
3. Decide, then append with `concurrency_scope=ConcurrencyScope(tail)`, narrowed to the event types the decision depends on. When `tail == EventSequenceNumber.UNAVAILABLE` (no matching events yet) use `ConcurrencyScope(expects_no_matching_event=True)` instead, because an unavailable sequence number disables the check.
4. On `result.concurrency_violations`, repeat from step 1; never append the stale result.

Constraint and scope details are in the Python reference of `cratis-chronicle-constrain-append`. Appends for different event sources are separate appends, not one transaction. In an Arc application, return the events from the command and let Arc append them, with `ForEventSource(..., concurrency_scope=...)` for another event source (`cratis-arc-declare-command`).
