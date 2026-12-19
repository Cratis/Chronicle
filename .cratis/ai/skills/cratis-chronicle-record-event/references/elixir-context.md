<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/elixir-context.md -->
# Elixir: audit context, units of work and append errors

Names below are illustrative. `Cratis.Chronicle` delegates the functions shown here.

## Who, why and which operation

Every stored event carries an identity (who), a causation chain (what led to it) and a correlation ID (which operation). All three are **process-scoped**: set them once where a request or job enters, and every append from that process carries them. They are not inherited by spawned processes.

```elixir
alias Cratis.Chronicle.{Auditing.CausationManager, Correlation.CorrelationId, Identity}

Cratis.Chronicle.set_correlation_id(CorrelationId.create())
Cratis.Chronicle.set_identity(Identity.new(operator.id, operator.name, operator.user_name))
CausationManager.clear()
CausationManager.define_root(%{request_id: request_id})
CausationManager.add("Access.OpenGate", %{gate_id: gate_id})

try do
  EventLog.append(gate_id, %GateOpened{opening_width: 120})
after
  Cratis.Chronicle.clear_correlation_id()
  Cratis.Chronicle.clear_identity()
  CausationManager.clear()
end
```

Always reset in `after`: a server may reuse one process for several requests, and leftover context leaks into the next one.

| Context | Set, read, reset | When nothing is set |
| --- | --- | --- |
| Identity | `set_identity(identity)`, `current_identity()`, `clear_identity()` | The event records `Identity.system()`, so a person's action looks like a system action |
| Correlation | `set_correlation_id(id_or_string)`, `current_correlation_id()`, `clear_correlation_id()` | Each append gets a new random ID; two appends share one only if you set it. `clear_correlation_id()` stores a fresh ID rather than removing it |
| Causation | `CausationManager.define_root(properties)`, `add(type, properties)`, `get_current_chain()`, `clear()` | Only an empty root entry and the client's own append entry are recorded |

- **Identity:** `Identity.new(subject, name, user_name \\ "", on_behalf_of \\ nil)`. Pass the person as `on_behalf_of` when a system actor acts for them; the whole chain is stored. `Identity.without_duplicates(identity)` drops repeated subjects from a long chain. Well-known values: `Identity.system()`, `Identity.not_set()`, `Identity.unknown()`.
- **Correlation:** `CorrelationId.create()` makes a new ID; `CorrelationId.new(string)` wraps one received from a caller.
- **Causation:** the `type` names the step, typically the command's full name. Properties are stored permanently with every event: no secrets or personal data.
- **One call only:** `identity:`, `correlation_id:` and `causation:` (a list of `Cratis.Chronicle.Auditing.CausationEntry.new(type, properties)`) on an append override the process context for that call.
- **Another process:** read `current_correlation_id()` and `current_identity()` before spawning and set them again inside the task; give the task its own causation root.

## Unit of work

`Cratis.Chronicle.decide/2` is the default (see the main reference). Alternatives:

| Form | Behaviour |
| --- | --- |
| `Cratis.Chronicle.with_unit_of_work(fn unit -> ... end)` | Commits whatever the function returns, including an error tuple, and returns that value. **Raises** when the commit is refused (`Cratis.Chronicle.ReadModels.DecisionConflict` for a stale decision read, otherwise `RuntimeError`) and rolls back when the function raises. Use `decide/2` when a refusal must be a value |
| `unit = Cratis.Chronicle.begin_unit_of_work()` | You own it: `UnitOfWork.commit(unit)` returns `:ok` or `{:error, reason}`; `UnitOfWork.rollback(unit)` discards. After a failed commit the unit stays current until you retry or roll back. Stop it with `Agent.stop(unit)` when done |

`UnitOfWork` is `Cratis.Chronicle.Transactions.UnitOfWork`. While a unit is current in the process, plain `append` and `append_many` buffer into it instead of writing. Inspect with `Cratis.Chronicle.current_unit_of_work()`, `UnitOfWork.has_current?()`, `UnitOfWork.get_events(unit)`, `UnitOfWork.is_completed?(unit)`, `UnitOfWork.is_success?(unit)` and `UnitOfWork.last_committed_sequence_number(unit)`. `UnitOfWork.on_completed(unit, fn unit -> ... end)` runs a callback after commit or rollback. A unit is current only in the process that began it: in another process, `UnitOfWork.set_current(unit)` adopts it, and `UnitOfWork.try_get_for(correlation_id)` finds one by its correlation ID (`{:ok, unit}` or `:error`).

A unit targets one namespace and one event sequence; buffering for another raises `ArgumentError`. Exceptions that signal a programming error, not a business outcome: `NoUnitOfWorkStarted` (asked for the current unit when none exists), `UnitOfWorkIsAlreadyCommitted`, `UnitOfWorkIsAlreadyRolledBack` (all in `Cratis.Chronicle.Transactions`).

## Errors to react to

Plain `append` and `append_many` return `:ok` or one of these. The `*_with_result` forms return the refusal as `{:error, %AppendResult{}}` instead of the first three rows; every other row is the same.

| `{:error, reason}` | Meaning | Reaction |
| --- | --- | --- |
| `{:constraint_violations, violations}` | A constraint or the event schema refused the event | Business outcome: report it. `violations` are raw kernel maps here; use `append_with_result` for the named `constraint_name` and `message` |
| `{:concurrency_violations, violations}` | The guarded tail moved | Re-read and re-decide. On an `AppendResult` each violation names `event_source_id`, `expected_sequence_number` and `actual_sequence_number` |
| `{:append_errors, errors}` | The kernel rejected the append for another reason | Report; do not retry unchanged |
| `:not_connected` | No channel yet, or reconnecting | Wait for readiness or fail the request |
| `{:incompatible_server, response}` | Client contracts and kernel do not match | Deployment mismatch; align them, do not retry |
| `{:unknown_event_type, module}` | The struct does not `use Cratis.Chronicle.Events.EventType` | Fix the code |
| `{:payload_too_large, size, limit}` | Serialized payload above the limit (4 MiB by default), refused before sending | Split the batch or shrink the event. `config :cratis_chronicle, max_payload_bytes: bytes` raises the limit only if the kernel accepts it; `:infinity` disables the guard |
| `{:unknown_event_source, source}`, `{:event_stream_does_not_belong_to_event_source, source, stream}`, `{:event_routing_contradicts_event_source, source, dimension, expected, actual}`, `{:event_stream_without_event_source, stream}` | The declared route does not resolve; nothing was sent | Fix the route options |
| `{:duplicate_concurrency_scope, source_id}`, `{:incompatible_concurrency_scopes, source_id, keys}` | One batch or unit holds unequal guards for one source ID | Use one guard per source ID per batch |
| `:prepared_event_belongs_to_another_sequence` | A prepared event was appended with another client, namespace or sequence | Prepare it with the same options |
| `{:too_many_event_locators, 500}` | `Streams.get_metadata/2` was given more than 500 positions | Read in pages |

A call naming a client that was never started raises `ArgumentError` ("no persistent term stored with this key"): fix the `:client` option or the supervision order.

A transport error after sending does not prove the event was not stored. Reconcile by reading before appending again.
