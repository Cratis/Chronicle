<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/elixir-recovery.md -->
# Elixir: recover, skip and remove observers

These calls change kernel state; inspection comes first (`cratis-chronicle-inspect-observer` where installed). Each applies to any observer: reactor, reducer or projection. `observer` is the observer ID or the reactor/reducer module; options are `:client`, `:namespace` and `:event_sequence_id` (default event log). With `alias Cratis.Chronicle.{Observers, Jobs}`:

| Call | Returns `{:ok, ...}` with | Meaning |
| --- | --- | --- |
| `Observers.retry_partition(observer, partition)` | `:started`, `:partition_not_found`, `:observer_quarantined`, `:partition_quarantined`, `:accepted`, `:unknown` | `:started`: a recovery started or resumed. `:partition_not_found`: nothing failed there. A quarantine outcome means clear the quarantine first. `:accepted`: the kernel runs it as a job; the job holds the result |
| `Observers.clear_partition_quarantine(observer, partition, retry_immediately: true)` | `%{outcome: :cleared \| :not_found \| :not_quarantined \| :accepted \| :unknown, retry_outcome: ...}` | Releases one partition and, by default, retries it at once; `retry_outcome` is a retry outcome from the row above |
| `Observers.clear_observer_quarantine(observer)` | `:ok` (no tuple) | Releases a whole quarantined observer |
| `Observers.fast_forward(observer_id)` | `%FastForwardResult{outcome, previous_next_event_sequence_number, next_event_sequence_number}`; outcome `:fast_forwarded`, `:already_at_tail`, `:replaying`, `:not_available`, `:accepted` | **Skips** every unhandled event and discards the observer's failed partitions. State already built is kept, so the skipped events are missing from it. A replaying observer is left alone. Takes the ID string only |
| `Observers.remove(observer_id)` | `%RemovalResult{outcome, blocking_namespace}`; outcome `:removed`, `:observer_not_found`, `:observer_active`, `:observer_subscribed`; `RemovalResult.removed?(result)` | Deletes an observer whose declaring code is gone, across the **whole event store**. Refused while it runs or a client subscribes in any namespace (`blocking_namespace` names it): stop the declaring application first. Read model data and sink containers are left in place. Takes the ID string only |

A transport `{:ok, ...}` is not success: match the outcome. `{:error, reason}` is a transport or kernel failure.

## Jobs

Replay, recovery and similar kernel work run as jobs. Read them with `Jobs.all/1`, `Jobs.get/2` and `Jobs.steps/2` (see `cratis-chronicle-inspect-observer` where installed).

- `Jobs.stop(job_id)`, `Jobs.resume(job_id)` (a stopped job) and `Jobs.delete(job_id)` return `:ok` or `{:error, reason}`. They are operator actions: do them only when asked.
- `job.status` is one of `:none`, `:preparing_job`, `:preparing_steps`, `:starting_steps`, `:running`, `:completed_successfully`, `:completed_with_failures`, `:stopped`, `:failed`, `:removing`. Only `:completed_successfully` proves the work was done.
- `job.progress` has `total_steps`, `successful_steps`, `failed_steps`, `stopped_steps`, `completed?`, `stopped?` and `message`.

There is no client call to replay an observer or one partition; use the Workbench or operator tooling (`cratis-chronicle-cli-operations` where installed).
