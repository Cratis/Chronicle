<!-- cratis-ai-managed: skills/cratis-chronicle-inspect-observer/references/csharp.md -->
# C# observer delivery

## Contents

- Compare the registration and checkpoint
- Inspect subscription and tail
- Check the affected partition
- Append-completion wait
- Check a reported replay or catch-up
- Change calls an operator may authorize
- Not supported in this SDK
- Recover a failed partition

Use the `Cratis.Chronicle` package and the application's connected `IEventStore` (`Cratis.Chronicle`), scoped to the write's store and namespace. Names below are illustrative. Start with the successful append's `result.SequenceNumber` (`write`), its sequence ID (`sequence`), the configured observer ID (`id`) and its expected partition key (`key`). Don't append another event to test delivery.

## Compare the registration and checkpoint

```csharp
var rows = await eventStore.Observers.GetAll();
var row = rows.SingleOrDefault(r => r.Id == id && r.EventSequenceId == sequence);
if (row is null) return; // Check scope and registration, not lag.
var last = row.LastHandledEventSequenceNumber;
var next = row.NextEventSequenceNumber;
bool? behind = last.IsActualValue && write.IsActualValue ? last.Value < write.Value : null;
var activity = (row.Type, row.RunningState, row.RunningStateChangedAt, row.HandledEventCount);
```

Don't turn a failed read into an empty list. On the registering host, `await eventStore.WaitForRegistration()` (`Cratis.Chronicle.Registrations`) waits for the local registration run: inspect its `IsSuccess`, `Failure` and `Failures` rather than treating a wait timeout as an artifact failure.

`RunningState` is `Active`, `Suspended`, `Replaying`, `Disconnected`, `Quarantined` or `Unknown`; a null transition time means unavailable. `HandledEventCount` is approximate (it can lag, drift or over-count); never bill from it or use it to prove completion. `next` is expected, not handled. Check `IsActualValue` before displaying or comparing any position: zero is real; `BeforeFirst`, `Max` and `Unavailable` are not. Even `behind == false` does not prove partition success.

## Inspect subscription and tail

On a host that knows the artifact, read its state rather than inferring a subscription from the list:

```csharp
var handler = eventStore.Reactors.GetHandlerFor<DispatchNotice>();
var inputs = handler.EventTypes; // Configured event types and generations on this host.
var state = await handler.GetState();
var delivery = (state.IsSubscribed, state.RunningState, state.LastHandledEventSequenceNumber,
                state.NextEventSequenceNumber, state.TailEventSequenceNumber);
```

- For a reactor or reducer use `eventStore.Reactors.GetStateFor<DispatchNotice>()` or `eventStore.Reducers.GetStateFor<StockBalanceReducer>()` (await either). Both accept a runtime `Type` instead. Their registered handlers also expose `GetState()`, `GetFailedPartitions()` and `EventTypes`; use `GetHandlerById(id)` on the corresponding collection with the reactor or reducer ID when there is no convenient CLR type.
- For a projection use `await eventStore.Projections.GetStateFor<StockListingProjection>()`; for a model-bound projection use `GetStateForModel<StockListing>()` or `GetStateForModel(typeof(StockListing))`. The model lookup also works for a fluent projection. `GetProjectionIdForModel<StockListing>()` on the same collection resolves its configured ID. `eventStore.Projections.GetHandlerFor<StockListingProjection>()` returns the registered handler with `Id`, `GetState()` and `GetFailedPartitions()`.
- For the whole event log's tail use `await eventStore.EventLog.GetTailSequenceNumber()` only when that is the sequence in question. To restrict the tail to an observer's inputs, call `GetTailSequenceNumberForObserver(typeof(DispatchNotice))` on the sequence, or pass `filterEventTypes: inputs` when you already hold the event types. No tail is a checkpoint.
- For webhook **definitions**, `await eventStore.Webhooks.GetAll()` lists the store's definitions, not live namespace subscriptions. Match `Identifier` and `EventSequenceId`; inspect `EventTypes`, `GenerationDelivery`, `IsActive` and `IsReplayable`. Replay policy is not replay status; don't export the target definition.

## Check the affected partition

```csharp
var failures = await eventStore.FailedPartitions.GetFailedPartitionsFor(row.Id);
foreach (var failure in failures.Where(f => f.Partition.Value == key))
{
    var identity = (failure.Id, failure.ObserverId, failure.Partition);
    var quarantined = failure.IsQuarantined; // null = unknown
    foreach (var attempt in failure.Attempts.OrderBy(a => a.Occurred))
    {
        var evidence = (attempt.Occurred, attempt.SequenceNumber, attempt.Kind);
        // Messages and StackTrace are private diagnostics, not report fields.
    }
}
```

A returned record is usually unresolved; if `IsResolved` is true, treat it as resolved. It is usually a failure, but a deferred partition (such as a webhook waiting out its target) can have empty `Attempts` or keep earlier ones. Chronicle normally deletes a record when the partition recovers or the observer is fast-forwarded past it; absence means only that the lookup found no match, not recovery. `IsQuarantined` can be null (unknown). A different partition or attempt position does not identify this write. `Kind` is `Handling`, `Timeout`, `Disconnected` or `Unknown` (default); don't infer rejection from a timeout. With no matching failure, verify the persisted result or external effect independently.

- For a cross-observer incident use `await eventStore.FailedPartitions.GetAllFailedPartitions()` in this namespace. For a known reactor or reducer use its collection's `GetFailedPartitionsFor<T>()` or `GetFailedPartitionsFor(typeof(T))`.
- For projections use `eventStore.Projections.GetFailedPartitionsFor<StockListingProjection>()` or `GetFailedPartitionsForModel<StockListing>()`; the latter accepts a runtime model `Type` too. `GetFailedPartitionsFor(Type)` accepts either projection or model type.

## Append-completion wait

Only the original accepted append result can wait: `var completion = await result.WaitForCompletion();` (`Cratis.Chronicle.Observation`) waits for the observers that handle the appended event types and the observers subscribed to all events, reactors included, each through the last event in the append that it handles. An observer whose tag, event source type or event stream type filters exclude the whole append does not hold the wait, but only when the server can verify that: the observer is subscribed and the append covers a bounded range. Otherwise, as for a disconnected observer or an append range it cannot bound, the server waits through the last appended event of the observer's event types even if its filters exclude that event, so a filtered observer can hold the wait until the timeout. A kernel-owned reactor that is not subscribed in the namespace is skipped, not waited for. The wait lasts until the slowest of those observers has caught up or the time budget runs out: a reactor making a slow external call delays the caller. An observer with a failed partition is not waited for; its failure is returned without it catching up. Inspect `IsSuccess`, `TimedOut`, `OutstandingObservers` and `FailedPartitions`; timeout with no recorded failure is inconclusive. Both completion and registration waits accept a `TimeSpan`; the default is five seconds unless overridden by `CHRONICLE_TEST_TIMEOUT_SECONDS`, or infinite with a debugger attached.

## Check a reported replay or catch-up

```csharp
var jobs = await eventStore.Jobs.GetJobs(); // Identify the matching operation, not just the newest job.
var job = await eventStore.Jobs.GetJob(jobId);
if (job is not null)
{
    var summary = (job.Type, job.Status, job.Progress);
    var steps = (await job.GetJobSteps()).Select(s => (s.Id, s.Type, s.Status, s.Progress));
}
```

Use the correlated job ID. Missing detail does not establish completion. For definition changes apply the shared policy table, then verify the actual job and result. Stop before retrying, replaying, fast-forwarding or changing a job.

## Change calls an operator may authorize

These are not inspection. Run one only on an explicit, authorized request, after the evidence above, and read the state again afterwards.

| Call | Result to check |
| --- | --- |
| `await eventStore.Jobs.Stop(jobId)` | `JobCommandResult`: `Accepted`, otherwise `Refusal` is `NotFound` (also reported for a `Failed` job), `JobIsCompleted`, `JobIsNotRunning` or `CouldNotPersist`. Accepted is not finished |
| `await eventStore.Jobs.Resume(jobId)` | `JobCommandResult`: `Accepted`, otherwise `Refusal` is always `NotResumed`, including for a missing or `Failed` job. Resuming a completed job reports `Accepted` while its record is still kept, so read its status before reporting it resumed |
| `await eventStore.Jobs.Delete(jobId)` | Nothing; a later `GetJob` returning null does not tell success from cleanup |
| `await eventStore.Observers.Remove(observerId)` | `ObserverRemovalResult`: `IsRemoved`, otherwise `Outcome` is `ObserverNotFound`, `ObserverActive` or `ObserverSubscribed`, and `BlockingNamespace` names where |

- **Job status** is `PreparingJob`, `PreparingSteps`, `StartingSteps`, `Running`, `CompletedSuccessfully`, `CompletedWithFailures`, `Stopped`, `Failed` or `Removing`.
- **Waiting for a job** (`Cratis.Chronicle.Jobs`): the single-job wait polls `GetJob(jobId)`, while the drain polls `GetJobs()`; a failed job-list storage read can come back as an empty list. `await eventStore.Jobs.WaitTillJobCompletesOrIsDeleted(jobId, timeout)` returns the job once a poll sees it `CompletedSuccessfully`, `CompletedWithFailures` or `Failed`, or `null` once a poll does not find it. `null` means not found, not successful: a job that succeeds is normally removed (replay included), a deleted job is gone, and a `RetryFailedPartition` job that ends `CompletedWithFailures` is removed too (one that ends `Failed` is kept until cleanup). Confirm with the observer's state and failed partitions. A stopped job does not end the wait. Don't use `WaitTillJobProgressCompleted`: it waits for the job's progress to report completed, not for a final status, and times out when the job is already gone. `WaitForJobsToDrainSuccessfully(timeout)` returns once a poll finds no jobs or all returned jobs are `CompletedSuccessfully`. It throws `JobFailedWhileWaiting` (with the `Job`) when a poll sees one `Failed` or `CompletedWithFailures`; a job removed between polls goes unseen, so a drain is not proof of success or that no jobs remain. The default timeout is the same as for the append-completion wait. The timeout cancels only the delay between polls: an expired wait throws `TaskCanceledException` and is inconclusive, and a poll already in progress can still return a result after the deadline.
- **Removing an observer** is for one whose declaring code is gone and that stays `Disconnected`. It covers every namespace of the store. A reactor or reducer is refused while it runs or has a subscribed client in any namespace; a projection is refused while a connected client is tracked as declaring it, not merely because its kernel subscription is active. Stop the declaring application first. Read model data and sink storage are left untouched.
- Retry, quarantine clearance, replay and fast-forward for a reactor are in `cratis-chronicle-react-to-fact`.

## Not supported in this SDK

- **Generic single-observer detail by arbitrary ID and sequence** on `Observers`: filter `GetAll()` for the checkpoint; use the typed state reads above or scoped Workbench for further inspection.
- **Owner, subscribed event types/generations and replayability on the observer list row**: check the owning service's deployed definition and applicable handler or webhook metadata. Don't infer these from `Type`, progress or `RunningState`.

## Recover a failed partition

For handler-side page processing, see [pages and recovery](../../cratis-chronicle-react-to-fact/references/csharp-pages.md). After repair and authorization, use the registered reactor type and the partition from its failure record:

```csharp
using System.Threading.Tasks;
using Cratis.Chronicle;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;

public static class Recovery
{
    public static Task<ReactorPartitionRetryOutcome> Retry<T>(IEventStore store, Partition partition)
        where T : IReactor => store.Reactors.RetryFailedPartitionFor<T>(partition);
}
```

`Started` means recovery started; `Accepted` means a job was accepted. Neither proves completion. `PartitionNotFound` means no matching failure; `ObserverQuarantined` and `PartitionQuarantined` identify different fences. Treat `Unknown` and unrecognized values as inconclusive. Re-read `await store.Reactors.GetFailedPartitionsFor<T>()`. A record for the `Partition` with `IsResolved` false means it is still unresolved: inspect `IsQuarantined` and `Attempts`. Absence only means the record is gone; fast-forward also deletes it without delivering anything. Verify the partition's persisted result or external effect before reporting recovery.

With explicit authorization, `await store.Reactors.ClearFailedPartitionQuarantineFor<T>(partition, retryImmediately: false)` requests clearance of only the partition fence, without an immediate retry; automatic retries then resume on the normal retry schedule. The default also requests an immediate retry. Read `Outcome` (`Cleared`, `NotFound`, `NotQuarantined`, `Accepted`, `Unknown`); `Accepted` does not confirm clearance. Examine `RetryOutcome` only for `Cleared` when an immediate retry was requested; it does not prove recovery completed. These extensions require an `IReactors` implementation supporting `IReactorPartitionRecovery`.

**Common mistakes:** Don't use these reactor extensions on `store.Projections` or `store.Reducers`; neither offers per-partition retry. Their `Replay<T>()` requests a whole replay: retain the returned job ID and follow it with the jobs reads above.
