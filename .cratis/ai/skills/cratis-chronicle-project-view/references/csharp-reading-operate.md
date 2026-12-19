<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-reading-operate.md -->
# Wait for and operate a projection in C#


## Wait for a projection

A successful append does not mean the read model is updated. When a caller must read its own change:

```csharp
using Cratis.Chronicle.Observation;

var result = await eventStore.EventLog.Append(orderId, new OrderPlaced(customerId, "A-1"));
if (!result.IsSuccess) return;
var completion = await result.WaitForCompletion();
if (!completion.IsSuccess) return;
```

Check `result.IsSuccess` before waiting and `completion.IsSuccess` before querying. Waiting does not make the append and the query atomic. For tooling, `eventStore.Projections.GetHandlerFor<OrderProjection>()` returns a handler with `WaitTillActive()`, `WaitTillSubscribed()` and `WaitTillReachesEventSequenceNumber(number)`, each with an optional timeout. Without a sequence number, `await eventStore.Projections.WaitTillCaughtUp<OrderProjection>(timeout)` waits for the event types it handles as of the call (5 seconds by default); check `IsCaughtUp`, `TimedOut` and `FailedPartitions`. Use `handler.WaitForState(runningState)` for a specific state.

## Operate a projection

| Call on `IProjections` | Effect |
|---|---|
| `Replay<TProjection>()`, `Replay(projectionId)` | Rebuild from the start of the sequence; returns a job id. Call it from code for automation; an operator-driven replay goes through the CLI (`cratis-chronicle-cli-operations` where installed) or the Workbench. |
| `FastForward<TProjection>()`, `FastForward(projectionId)` | Skip the unhandled backlog and discard failed partitions. Nothing is repaired; use only to abandon that backlog. |
| `GetStateFor<TProjection>()`, `GetStateForModel<TReadModel>()` | `ProjectionState`: running state, subscribed, next, last handled and tail sequence numbers. |
| `GetFailedPartitionsFor<TProjection>()`, `GetFailedPartitionsForModel<TReadModel>()` | Partitions that stopped on a failing event. |
| `GetProjectionIdFor<TProjection>()`, `GetProjectionIdForModel<TReadModel>()` | The deployed projection id. |

After an authorized replay, reject `JobId.NotSet`: there is no accepted job to wait for. With `using Cratis.Chronicle.Jobs;`, call `var job = await eventStore.Jobs.WaitTillJobCompletesOrIsDeleted(jobId, timeout);`. A timeout is inconclusive. If a job is returned, require `job.Status == JobStatus.CompletedSuccessfully`. The command job can disappear and its completion means the replay started, not that the rebuild finished. In either case, wait with a deadline for the target projection to leave replay and handle the expected position, check its failed partitions, and read back the expected rebuilt result.

Diagnosis of a stuck or failed projection is taught by `cratis-chronicle-inspect-observer` (where installed).

## Ad-hoc declaration query

`await projections.Query(declaration, eventSequenceId)` runs a projection declaration without registering it and returns a `ProjectionQueryResult` whose `ReadModelEntries` contains one JSON string per instance. It reads at most 1,000 matching events from the start of the sequence, stores nothing and throws `UnableToQueryProjection` for an invalid declaration. Use it for small, bounded investigations only. Register graphs and query the graph sink instead. In text, set `automap` or `no automap` in a join’s `with` block to override its scope. Keep the declaration as the source of truth; code generation loses the override.

For example, with a registered `Shipping.ParcelTotals` model and an event containing `Units` and `UnitWeight`, preview the accumulated weight without introducing a stored collection:

```csharp
var preview = await projections.Query("""
    projection ParcelWeights => Shipping.ParcelTotals
      from ParcelLoaded
        add Weight by Units * UnitWeight
    """);
foreach (var json in preview.ReadModelEntries) Console.WriteLine(json);
```

Match registered identifier and property casing. Do not confuse this preview with `ProjectionResult<T>` (state `ReadModel`, `ProjectedEventsCount`, `LastHandledEventSequenceNumber`); `Query` returns JSON entries, not progress or a guard.
