<!-- cratis-ai-managed: skills/cratis-chronicle-inspect-observer/references/elixir.md -->
# Inspect a Chronicle observer from Elixir

Use the running application's supervised Chronicle client. Its configuration selects the event store and default namespace. Omit `:client` only if the write used the default `Cratis.Chronicle.Client`; supply `:namespace` if the write overrode it. Names below are illustrative.

## Find the registration and partition history

Given the accepted write's `sequence_id`, the configured `observer_id` (a string), and the expected `partition` key:

```elixir
alias Cratis.Chronicle.{Observers, FailedPartitions, Jobs}
opts = [client: :shipping_chronicle, namespace: "dispatch"]

with {:ok, rows} <- Observers.get_all(opts),
     %{} = row <- Enum.find(rows, &(&1.id == observer_id and &1.event_sequence_id == sequence_id)),
     {:ok, failures} <- FailedPartitions.get_for(observer_id, opts) do
  histories = for f <- failures, f.partition == partition do
    {f.id, f.observer_id, f.partition, Enum.map(f.attempts, &{&1.occurred, &1.sequence_number})}
  end

  {:ok, row, histories}
else
  nil -> :registration_not_found
  {:error, _} = error -> error
end
```

- Read `row.type` and `row.owner` to distinguish observer kind and client versus kernel ownership. `row.event_types` contains wire maps with `:Id`, `:Generation` and `:Tombstone`; match type and generation rather than assuming the observer consumes every append.
- `row.running_state` is `:active`, `:suspended`, `:replaying`, `:disconnected`, `:quarantined` or `:unknown`. It describes the observer, not one partition.
- Compare `row.last_handled_event_sequence_number` with the accepted position. Zero is valid; the three highest unsigned 64-bit values are reserved, not progress. `row.next_event_sequence_number` is expected, not handled. `row.handled_event_count` measures activity, not position.
- For a namespace-wide incident use `FailedPartitions.get_all(opts)`. Each attempt also carries `messages` and `stack_trace` for private diagnosis; do not include them in reports. An empty history is not a delivery receipt.

## Check tail or jobs when needed

```elixir
alias Cratis.Chronicle.EventSequences.EventLog
seq_opts = Keyword.put(opts, :event_sequence_id, sequence_id)
EventLog.get_tail_sequence_number(nil, seq_opts)
EventLog.get_tail_sequence_number_for_observer(Shipping.DispatchReactor, seq_opts)
Observers.Lag.measure(seq_opts)
```

The first read uses the whole sequence; the second filters by a reactor or reducer module's handled event types, not by a live subscription. The default sequence is `"event-log"`. Tail reads normalize unavailable to zero, so zero alone cannot distinguish an empty sequence from its first event. `measure` returns `{:ok, entries}` or an error; entries contain `observer_id`, `last_handled`, `tail` and `lag` (tail minus last handled, floored at zero). Check for reserved positions before interpreting lag. For monitoring rather than incident inspection, the optional client setting `observer_lag: []` polls every 15 seconds and emits `[:chronicle, :observer, :lag]`; set `:interval` in milliseconds to change the cadence.

```elixir
Jobs.all(opts)
with {:ok, %{} = job} <- Jobs.get(job_id, opts),
     {:ok, steps} <- Jobs.steps(job.id, opts) do
  {:ok, job.type, job.status, job.progress, Enum.map(steps, &{&1.type, &1.status})}
end
```

Use the namespace list to find a relevant job ID; `{:ok, nil}` from `get` means not found, not completed. `get_jobs`, `get_job` and `get_job_steps` are aliases for `all`, `get` and `steps` respectively.

## Append-completion wait

No append result is needed: with the accepted actual position, `EventLog.wait_for_sequence_number(position, seq_opts)` waits in that scope; add `:timeout` in milliseconds to change the budget. With a successful `*_with_result` append, `AppendResult.wait_for_completion(result, opts)` waits on its last position; an unsuccessful one returns `{:error, :append_was_not_successful}`. The append-side helpers are taught in `cratis-chronicle-record-event`. `{:ok, %{success: success, failed_partitions: failures}}` carries no outstanding-observer list; a timeout returns a deadline-exceeded `{:error, %GRPC.RPCError{}}`, which is inconclusive. Both waits are keyed by position alone, so they cover every observer on the sequence: any whose last handled position is below the write keeps the wait outstanding, even if it doesn't consume this event type. Match failed partitions by observer ID and partition as above.

## Recover a partition

After fixing the cause, `Observers.retry_partition(observer, partition, opts)` (an observer ID or a reactor/reducer module; `:event_sequence_id` defaults to the event log) returns `{:ok, outcome}`. `:started` and `:accepted` mean the retry was taken, not that it finished. `:partition_not_found` means nothing failed there. `:observer_quarantined` and `:partition_quarantined` need the quarantine cleared first with `clear_partition_quarantine/3` (`retry_immediately: true` by default) or `clear_observer_quarantine/2`. `:unknown` is inconclusive: re-read the failed partitions for the same partition. Do not use `fast_forward/2`: it skips pending work.

## Not supported in this SDK

- Single-observer state with live subscription status, transition time or replayability: use the list for registration and progress, then scoped Workbench or operator diagnostics for missing evidence.
- Classified attempt kind and quarantine flags in the failed-partition list: consult scoped Workbench or operator diagnostics. Do not infer flags from history, or a failure category from message text.
