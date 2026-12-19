<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/references/elixir.md -->
# Effect boundaries in Elixir

## Append outcomes

Use `Cratis.Chronicle.EventSequences.EventLog` for the log. Names in the example are illustrative.

```elixir
EventLog.append_with_result(slot_id, %SlotReserved{reservation_id: reservation_id})
```

- Pattern-match `{:ok, result}`, `{:error, %AppendResult{} = result}` and `{:error, reason}` separately. For an atomic single-source batch use `append_many_with_result`; an empty batch is trivially successful. Inspect `success?`, `sequence_numbers`, `correlation_id`, `constraint_violations`, `concurrency_violations` and `errors` rather than interpreting a transport error as rejection.
- Correct schema or other constraint violations before retrying; reconsider a concurrency refusal from fresh state. Treat `AppendOutcomeUnknown`, an unclassified infrastructure error or an ambiguous transport error as indeterminate. Do not resend an unkeyed write because no correlated event was found.
- After confirmed append, `AppendResult.wait_for_completion(result)` returns `{:ok, %{success: ..., failed_partitions: ...}}` or `{:error, reason}`; use `:timeout` for a custom millisecond budget. A successful empty append yields a trivially successful wait.

## Prepared-content verification

Use `EventLog.prepare(event)` before the original send and keep its `{:ok, prepared}` snapshot. Pass it to `EventLog.append_prepared(source_id, prepared)`; append checks the snapshot's client, namespace and sequence. Staging in a current unit is not persistence. Do not treat preparation as duplicate protection.

Use `Streams.verify_content(position, prepared, event_source_id: source_id)` for a known position (or `EventSequence.verify_content(sequence, position, prepared, event_source_id: source_id)` for a selected sequence). Use the same destination; `:client`, `:namespace` and `:event_sequence_id` select it for `Streams`. Both operations also accept an event struct, which they encode again; use the snapshot to compare exactly what was sent. `{:ok, :equal}` confirms content, `{:ok, :different}` disproves it, and `{:ok, :unavailable}` or an error leaves it indeterminate. Never interpret unavailability as proof that no append happened.

Not supported in this SDK: keyed appends and effect receipts — delegate those guarantees to the owning service if needed. The detailed append result does not expose the retry flag or concurrency-check-performed field. The shared request completion adapters are for ASP.NET Core; complete and inspect the write before returning the Elixir service response.
