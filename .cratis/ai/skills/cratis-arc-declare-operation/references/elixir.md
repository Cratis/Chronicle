<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/elixir.md -->
# Returned-operation boundary

If a provider action must succeed **before commit**, send the command to a supported Arc host that owns both the operation and the business commit. There is no Elixir runner to configure. Calling the provider inside `handle/2` and rescuing an exception cannot compensate for an append failure after `handle/2` returns.

If the business can accept a request **before provider confirmation**, use an Elixir command (`cratis-arc-declare-command`) and react to its committed fact (`cratis-chronicle-react-to-fact`). For example, in a `Cratis.Arc.Command` with a `key: true` reservation ID field, a configured Chronicle store and a declared event type (names illustrative):

```elixir
def handle(%__MODULE__{seat: seat}, _ctx) do
  {:append, %SeatHoldRequested{seat: seat}}
end
```

The key supplies the default event source ID. Use that reservation identity to make the reactor's provider request idempotent. The event records a request, not a successful hold. `{:append, events, response}` adds client data; `{:ok, response}` returns data without appending. Neither executes the response. `{:error, results}` rejects the command. A bare operation struct or list is not a valid handler result.

## Not supported in this SDK

- Single operations, ordered batches, operation-plus-response/event returns, execution and compensation callbacks, dependency preflight and scoped system abilities — keep the entire pre-commit workflow on the owning host.
- Chronicle enrollment alongside operations, custom operation execution scopes, failure context, commit-disposition decisions (no participant, known noncommit, committed, unknown or mixed) and shared compensation timeout — do not infer a reversal from an Elixir error or client timeout. Reconcile provider and store state when the outcome is uncertain.
- Recovery summaries, per-invocation outcomes, operation pipeline assertions and declaration diagnostics — test and observe these on the host running the operations. For the post-commit alternative, verify the recorded fact and the reactor's behavior on redelivery instead.
