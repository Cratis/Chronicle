<!-- cratis-ai-managed: skills/cratis-orleans-jobs/references/csharp.md -->
# C# jobs reference

## Contents

- Host the silo
- Define a step
- Activation callbacks and checkpoints
- Define a job
- Start and manage jobs
- Lifecycle, recovery and placement
- Options
- Recovery, admission, tenancy and placement
- Workers
- Test a step
- State machines
- Gotchas
- Not supported in this SDK

Names such as `Reindex`, `IReindexShard`, `ShardSink` and `CacheWarmer` are illustrative.

## Host the silo

Packages: `Cratis.Choreography` (jobs, workers, state machines, hosting, in-memory storage), `Cratis.Choreography.Storage.MongoDB` or `Cratis.Choreography.Storage.Sql` (durable jobs storage), `Cratis.Choreography.Chronicle` (event-sourced state machines, the append action), `Cratis.Choreography.Arc` (the execute-command action).

Namespaces: `Cratis.Choreography.Hosting` (hosting, options, placement, admission), `Cratis.Choreography.Setup` (MongoDB and SQL jobs storage registration), `Cratis.Choreography.Storage` (`IJobsStorage`, in-memory jobs storage registration), `Cratis.Choreography.Jobs` (jobs, steps, keys, results, `JobsOptions`), `Cratis.Choreography.Jobs.Stages`, `Cratis.Choreography.Jobs.Placement`, `Cratis.Choreography.Storage.Jobs` (`JobState`, `JobStepState`, `JobQuery`, statuses), `Cratis.Choreography.Workers`, `Cratis.Choreography.Tenancy`, `Cratis.Choreography.StateMachines`, `Cratis.Choreography` (`WellKnownGrainStorageProviders`), `Cratis.Monads` (`Result`, `Catch`).

Default path: let Choreography host Orleans, add durable jobs storage and give your state types a codec.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddCratisChoreography(new CratisChoreographyOptions
{
    Clustering = ClusteringMode.MongoDB,
    ConnectionString = "mongodb://mongo:27017",
    ServiceId = "reindexing"
});
builder.Services.AddCratisChoreographyMongoDBJobsStorage(new MongoClient("mongodb://mongo:27017"));
builder.Services.AddSerializer(serializer => serializer.AddJsonSerializer(
    type => type == typeof(ReindexShardState)));
```

- `AddCratisChoreography(options)` on `WebApplicationBuilder` co-hosts the silo and registers serializers, job types, `IJobs`, the step throttle, jobs options, the jobs and job-steps grain storage, in-memory reminders and recovery. Options: `Enabled` (false skips hosting), `Clustering` (`Localhost` or `MongoDB`), `ClusterId`, `ServiceId`, `DatabaseName`, `ConnectionString`, `Storage` (`MongoDB` or `InMemory`), `Workflows` + `ConfigureWorkflows`, `Patching` + `ConfigurePatching`.
- `CratisChoreographyOptions.Local()` - localhost clustering and in-memory grain storage; it also registers in-memory jobs storage, so nothing else is needed for development and tests.
- With `Storage = MongoDB` (the default) you must register jobs storage yourself; without it the host starts and the first job fails.
- `AddCratisChoreographyMongoDBJobsStorage(client, options => ...)` - `DatabaseNameResolver` (`(scope, @namespace) => name`; default `{scope}+jobs`, or `{scope}+jobs+{namespace}` for a non-empty namespace), `TransientRetryCount`, `TransientRetryBaseDelay`, `SharedDatabases` (with `ITenancy` registered each jobs database has one owning namespace and other tenants' namespaces are refused; a listed legacy database keeps serving all and logs an error per other tenant).
- A database in `SharedDatabases` has no tenant isolation by default: each tenant there can list, stop and remove the others' jobs. Prefer one database per tenant. When the jobs cannot be moved yet, set `SeparateNamespacesInSharedDatabases = true` to give each scope and namespace its own collections. Jobs already in the default collections then become invisible to every namespace unless `LegacyJobsOwners[database]` names one owner, which sees all of them. Finish or copy the affected jobs and stop every silo before changing either setting; no records are moved.
- `AddCratisChoreographySqlJobsStorage(options => options.OptionsResolver = (scope, @namespace) => new DbContextOptionsBuilder<JobsDbContext>().UseSqlServer(...).Options)` - SQL Server, PostgreSQL or SQLite; migrations run on first use.
- `AddCratisChoreographyInMemoryJobsStorage()` - explicit in-memory jobs storage for a self-hosted silo.
- `IJobsStorage.Reset()` - call after emptying or recreating the store behind the job system.
- Codecs: request, step request, result and state types outside `Cratis.*` namespaces need an Orleans codec. Mark requests `[GenerateSerializer]` with `[Id(n)]` members; register state types with Orleans' JSON serializer in one `AddJsonSerializer` call. A missing one fails with "Could not find a copier for type".
- Self-hosted Orleans (off-path, only when the host already configures Orleans): on every silo call `AddCratisChoreographySerializers()`, register `ITypes`, `IJobTypes`/`JobTypes`, `IJobs`/`Jobs`, `IJobStepThrottle`/`JobStepThrottle`, `IOptions<JobsOptions>`, `AddGrainStorage<JobGrainStorageProvider>(WellKnownGrainStorageProviders.Jobs, ...)`, `AddGrainStorage<JobStepGrainStorageProvider>(WellKnownGrainStorageProviders.JobSteps, ...)`, `UseInMemoryReminderService()` and `AddCratisChoreographyJobsRecovery()`, plus a jobs storage registration.

## Define a step

```csharp
[GenerateSerializer]
public record ShardRequest([property: Id(0)] string Index, [property: Id(1)] string Shard);

public class ReindexShardState : JobStepState
{
    public string Index { get; set; } = string.Empty;
    public string Shard { get; set; } = string.Empty;
    public long Position { get; set; }
}

public interface IReindexShard : IJobStep<ShardRequest, JobStepResult, ReindexShardState>;

public class ReindexShard(
    [PersistentState(nameof(ReindexShardState), WellKnownGrainStorageProviders.JobSteps)]
    IPersistentState<ReindexShardState> state,
    IJobStepThrottle throttle,
    ILogger<ReindexShard> logger,
    ShardSink sink) : JobStep<ShardRequest, JobStepResult, ReindexShardState>(state, throttle, logger), IReindexShard
{
    protected override Task<Result<PrepareJobStepError>> PrepareStep(ShardRequest request) =>
        Task.FromResult(Result<PrepareJobStepError>.Success());

    protected override ValueTask InitializeState(ShardRequest request)
    {
        State.Index = request.Index;
        State.Shard = request.Shard;
        return ValueTask.CompletedTask;
    }

    protected override async Task<Catch<JobStepResult>> PerformStep(ReindexShardState currentState, CancellationToken cancellationToken)
    {
        await sink.Write(currentState.Index, currentState.Shard, currentState.Position, cancellationToken);
        return JobStepResult.Succeeded(currentState.Shard);
    }

    protected override ValueTask<JobStepResult?> CreateCancelledResultFromCurrentState(ReindexShardState currentState) =>
        ValueTask.FromResult<JobStepResult?>(null);
}
```

- Name the class like its interface without the leading `I` (`IReindexShard` → `ReindexShard`); the grain is found from the interface by that name. Steps and jobs are discovered; nothing is registered per type.
- `PrepareStep` - validate when the job prepares the step; return a `PrepareJobStepError` to refuse (`Unknown`, `WrongRequestType`, `CannotPrepare`, `UnexpectedErrorPreparing`).
- `InitializeState` - runs after successful validation, before the prepared marker is saved. Recovery can repeat it if the marker was not saved; make it replay-safe and copy everything the work needs into `State`.
- `PerformStep` - the work, off the activation, on a deep copy of state taken when the step was marked `Running`; changing the copy persists nothing. Return `JobStepResult.Succeeded(value)`, `JobStepResult.Failed(PerformJobStepError)` or `JobStepResult.Failed("message", ...)`; a thrown exception is a failed outcome. The token is cancelled when the job stops.
- `CreateCancelledResultFromCurrentState` - result for a stopped run; `null` when nothing can be derived.
- Members: `State`, `JobId`, `JobStepId`, `Identifier`, `Name`, `WriteStateAsync()`, `WriteCheckpointDebounced()`, `FlushDebouncedCheckpoint()` (each returns `Catch`). Callers can read a step's state through `IJobStep<,,>.GetState()`.
- Read a result: `result.TryGetFullResult<T>(out var value, out var error, jsonSerializerOptions)` or `result.TryGetError(out var error)`.
- Inject `IJobStepThrottle` and pass it to the base so `JobsOptions.MaxParallelSteps` bounds running step bodies.
- Leave `IJobStep` lifecycle calls to orchestration: `Prepare(object request)` / `Prepare(object request, JobStepStage stage)` validate, initialize, mark prepared and attempt to persist; `IJobStep<,,>.Prepare(TRequest request)` validates and initializes only. `Start(GrainId jobGrainId)` starts a prepared step, `Retry(GrainId jobGrainId, int attempt)` starts a later attempt, `Stop(bool removing)` stops or removes, `ReportStatusChange(JobStepStatus status)` records status and `ReportFailure(PerformJobStepError error)` reports failure.

## Activation callbacks and checkpoints

Move state forward only through `TryInvokeOnActivation`, never through the step's own grain reference.

```csharp
var checkpoint = await TryInvokeOnActivation<Catch>(() =>
{
    State.Position = nextPosition;
    return WriteStateAsync();
});
if (!checkpoint.TryGetResult(out var saved))
{
    return JobStepResult.Failed("Checkpoint callback was refused.");
}
saved.RethrowError();
```

- `TryInvokeOnActivation<T>(Func<Task<T>>)` returns the callback's value as `Result<T, ActivationCallbackRejected>`: capture (`TryInvokeOnActivation(() => Task.FromResult(State.Items.ToArray()))`, then `TryGetResult(out var items)`), do remote work outside, commit in a second callback as above. The outer result only checks admission; propagate or handle the inner `Catch` before claiming the write succeeded.
- Both overloads take an optional queue `CancellationToken` that cancels only callbacks not yet started.
- Refusals (`ActivationCallbackRejected`): `NoRun`, `StaleRun`, `Closed`, `Cancelled`. A started callback always completes; never call grains or remote systems, start unawaited work or await another callback inside one.
- `WriteCheckpointDebounced()` can return a successful `Catch` without writing. A successful status write, batch threshold (`StepCheckpointBatchInterval`) or timed flush (`StepCheckpointFlushInterval`) can make the progress durable. Check the returned `Catch` here too; use `WriteStateAsync()` when the caller needs a confirmed write, or override `CheckpointAfterEveryBatch => true` to write on each batch report.

## Define a job

```csharp
[GenerateSerializer]
public record ReindexRequest([property: Id(0)] string Index, [property: Id(1)] IReadOnlyList<string> Shards) : IJobRequest;

public interface IReindex : IJob<ReindexRequest>;

public class Reindex : Job<ReindexRequest, JobState>, IReindex
{
    protected override Task<IImmutableList<JobStepDetails>> PrepareSteps(ReindexRequest request) =>
        Task.FromResult<IImmutableList<JobStepDetails>>(
            [..request.Shards.Select(shard => CreateStep<IReindexShard>(new ShardRequest(request.Index, shard)))]);
}
```

- `PrepareSteps` (required) returns the complete plan; build entries only with `CreateStep<TStepInterface>(request)`. The job is already `PreparingJob`; if interrupted before the plan is durably attached, rehydration refuses `MissingStepPlan`. Test that each step request round-trips the host JSON options.
- Stages (off-path, only for ordered pipelines): `CreateStep<IWarmCaches>(warmRequest)` and `CreateStep<IReindexShard>(shardRequest, stage: 1)`; `JobStepStage.First` is stage 0. Every stage is prepared before any executes: read earlier-stage output in `PerformStep`, not `PrepareStep` or `InitializeState`. `GetFailureBehaviorFor(stage)` returns `JobStageFailureBehavior.StopJob` or `ContinueWithNextStage`.
- `[JobType("reindex")]` on the class pins the stored job type; otherwise it is the class name.
- Overridable properties: `KeepAfterCompleted`, `KeepAfterCompletedWithFailures`, `StartStepsInBackground`, `MaxActiveSteps` (`int?`), `CanRetryFailedSteps`.
- Overridable decisions: `ShouldRetryStep(stepId, result, attempt)`, `GetStepRetryDelay(failedAttempt)`, `GetActiveSilos()` (`null` means unknown: no leased step restarts), `CanResume()`, `GetJobDetails()` (returns `JobDetails`).
- Hooks: `OnBeforeStartingJobSteps()`, `OnBeforeResumingJobSteps()`, `OnBeforeDispatchingJobSteps(JobStepDispatchContext context)` (`context.InitializationMayBeIncomplete`), `OnAllStepsCompleted()`, `OnFailedToPrepare()`, `OnStopped()`, `OnStepCompletedOrStopped(stepId, result)`.
- Members: `State`, `JobId`, `JobKey`, `Request`, `ThisJob`, `Storage`, `AllStepsCompletedSuccessfully`, `WriteState()` (returns `Catch`).
- Outside input: add a method to the job interface that updates `State` and checks or propagates the `Catch` from `WriteState()`.
- The base carries resource-optimised placement and the jobs grain storage provider; do not add your own.

## Start and manage jobs

```csharp
public class ReindexJobs(IJobs jobs, IGrainFactory grainFactory)
{
    public Task<Result<JobId, StartJobError>> Start(string scope, string @namespace, ReindexRequest request) =>
        jobs.Start<IReindex, ReindexRequest>(new JobKey(scope, @namespace), request);

    public Task<StopJobResult> Stop(string scope, string @namespace, JobId id) => jobs.Stop(new JobKey(scope, @namespace), id);
    public Task<DeleteJobResult> Delete(string scope, string @namespace, JobId id) => jobs.Delete(new JobKey(scope, @namespace), id);

    public async Task<bool> IsDrained(string scope, string @namespace, JobId id) =>
        await jobs.StopAndDrain(new JobKey(scope, @namespace), id, TimeSpan.Zero) is DrainJobResult.Drained or DrainJobResult.Completed;

    public Task<IImmutableList<JobState>> Running(string scope, string @namespace) =>
        grainFactory.GetJobsManager(scope, @namespace).GetJobs(new JobQuery { Statuses = [JobStatus.Running] });
}
```

- `IJobs` (singleton): `Start<TJob, TRequest>(key, request)`, `Start<TJob, TRequest>(key, jobId, request)`, `Stop(key, jobId)`, `Delete(key, jobId)`, `Restart(key, jobId)` (failed job whose steps never ran), `ResumeFailed(key, jobId)` (from the prepared checkpoint; only once every silo runs 2.18+), `StopAndDrain(key, jobId, timeout)`.
- Results: `StopJobResult.Stopped`/`NotFound`/`UnknownJobType`/`Refused(JobId, StopJobError)` (`IsStopped`); `DeleteJobResult.Deleted`/`NotFound`/`UnknownJobType`/`Refused(JobId, RemoveJobError)` (`IsDeleted`); `DrainJobResult.Drained`/`TimedOut`/`Completed`/`NotFound`/`UnknownJobType`.
- `grainFactory.GetJobsManager(scope, @namespace)` returns `IJobsManager`: `Rehydrate()`, `Resume(jobId)` (`bool`), `ResumeIfRunning(jobId)`, `Stop(jobId)`, `RetryFailedSteps(jobId)`, `Delete(jobId)`, `GetJobs(JobQuery)` (`Type`, `Statuses`, `CreatedBefore`, `Skip`, `Take`), `GetAllJobs()`, `CleanupDeadJobs()`, and the generic `Start`/`GetJobsOfType` (require every silo to know the job and request types).
- `ResumeIfRunning` returns `Result<ResumeJobSuccess, ResumeJobError>`; `ResumeJobError` is either a `CannotResumeJobError` or `FailedResumingJobSteps`.
- Job state: `Status`, `StatusChanges`, `Created`, `Details`, `Request`, `DrainPending`, `Progress` (`TotalSteps`, `SuccessfulSteps`, `FailedSteps`, `StoppedSteps`, `UnreachableSteps`, `Stages`, `Message`, `IsCompleted`, `IsStopped`, `HasFailures`).

## Lifecycle, recovery and placement

Read [Lifecycle, recovery and placement](csharp-lifecycle-and-placement.md) before changing how jobs stop, drain, resume, retry, recover, use custom storage or are placed.

## Options

Register one `IOptions<JobsOptions>` instance on every silo; its properties are init-only.

```csharp
builder.Services.AddSingleton(Options.Create(new JobsOptions
{
    MaxParallelSteps = 4,
    MaxStepAttempts = 3
}));
```

Property names: `MaxParallelSteps`, `MaxConcurrentStepStarts`, `MaxActiveStepsPerJob`, `MaxStepAttempts`, `StepRetryBackoff`, `MaxStepRetryBackoff`, `StepCheckpointBatchInterval`, `StepCheckpointFlushInterval`, `StepStopTimeout`, `StepLeaseTimeout`, `JobWatchdogInterval`, `StepDeliveryMaxAttempts`, `StepDeliveryRetryDelay`, `MaxStepDeliveryRetryDelay`, `MaxInlineStepPlanSize`, `UnresolvableJobTimeout`, `UnresolvableJobWindow` (default zero, off: opt in to failing running jobs of a type no silo knows, only after every silo supports fenced removal and continuing failed jobs from checkpoints), `TerminalJobRetention`, `MaxTerminalJobsPerCleanup`, `DeadJobThreshold`, `CleanupCadence`, `MaxConcurrentCleanup`, `MaxConcurrentRehydration`. Count values below 1 are treated as 1.

## Recovery, admission, tenancy and placement

```csharp
public sealed class ReindexJobsManagerKeys(TenantCatalog catalog) : IJobsManagerKeys
{
    public async Task<IEnumerable<JobsManagerKey>> GetKeys(CancellationToken cancellationToken) =>
        (await catalog.All(cancellationToken)).Select(tenant => new JobsManagerKey(tenant.Scope, tenant.Namespace));
}
```

- Recovery catalog: implement `IJobsManagerKeys`; implementations are discovered and built from the container, so a singleton registration is needed only to control construction. Return every pair you pass to `GetJobsManager` and `JobKey`.
- `silo.AddJobAdmission<TAdmission>()` with `TAdmission : IJobAdmission` - `Task<bool> MayRun(JobAdmissionRequest request, CancellationToken)`; the request carries `JobKey`, `JobId`, `JobType`, `Request`.
- `silo.AddTenancy<TTenancy>()` with `TTenancy : ITenancy` - `string? Current`, `string? TenantFor(scope, @namespace)`, `IDisposable Establish(tenant)`.
- `silo.AddJobPlacement()` / `silo.AddJobPlacement<TDirector>()` and `silo.AddJobStepPlacement()` / `silo.AddJobStepPlacement<TDirector>()` with `TDirector : IPlacementDirector` (registered as a singleton); the director throws `NoEligibleJobWorker(target.GrainIdentity, "reason")` when no silo qualifies.
- `silo.UseJobStepParallelismFromSiloMetadata()` - read each silo's step throttle from silo metadata key `cratis.jobs.max-parallel-steps` (pass another key to override).

## Workers

```csharp
[GenerateSerializer]
public record WarmRequest([property: Id(0)] int Limit);

public interface IWarmCache : IGrainWithBackgroundTask<WarmRequest, int>
{
    Task<bool> Begin(WarmRequest request);
}

public class WarmCache(CacheWarmer warmer) : GrainWithBackgroundTask<WarmRequest, int>, IWarmCache
{
    readonly SemaphoreSlim _inputGate = new(1);
    WarmRequest _request = new(0);

    public async Task<bool> Begin(WarmRequest request)
    {
        await _inputGate.WaitAsync();
        try
        {
            if (!await Start())
            {
                return false;
            }

            _request = request;
            return true;
        }
        finally
        {
            _inputGate.Release();
        }
    }

    protected override async Task<PerformWorkResult<int>> PerformWork()
    {
        await _inputGate.WaitAsync();
        WarmRequest request;
        try
        {
            request = _request;
        }
        finally
        {
            _inputGate.Release();
        }

        return new() { Result = await warmer.Warm(request.Limit) };
    }
}
```

- `Start(cancellationToken)` is protected: expose your own grain method. It returns `false` while a task is active or after success. Failure or cancellation clears the task so a later call can start again. With the illustrative `CacheWarmer` service registered, gate the request handoff as shown: only an accepted start publishes the immutable input, and the worker snapshots it before doing work. The start token is checked only before `PerformWork`; handle in-flight cancellation separately.
- Callers: `GetWorkStatus()` (`GrainWithBackgroundTaskStatus`), `GetException()`, `GetResult()` (`Result<PerformWorkResult<TResult>, WorkerGetResultError>`). `PerformWorkResult` has `Result`, `Error` (`PerformWorkError`), `Exception`, `IsSuccess`.

## Test a step

```csharp
var silo = new TestKitSilo();
silo.AddService(Options.Create(new JobsOptions()));
silo.AddService<IJobStepThrottle>(new PassThroughThrottle());
silo.AddService<ILogger<ReindexShard>>(NullLogger<ReindexShard>.Instance);

var key = new JobStepKey(Guid.NewGuid(), "scope", "namespace");
var step = await silo.CreateGrainAsync<ReindexShard>(Guid.NewGuid(), keyExtension: key);

var run = step.BeginTestRun();
var performed = await run.Perform(new ReindexShardState { Shard = "a" });
await run.CallbacksSettled;
```

- `PassThroughThrottle` is your own `IJobStepThrottle` (`AcquireAsync` completes, `Release` does nothing).
- `BeginTestRun(activation)` takes an optional `TaskScheduler`. Run members: `Activation`, `IsOnActivation`, `Cancellation`, `AdmissionOpen`, `CallbacksSettled`, `Perform(state)`, `Stop()`, `CloseAdmission()`.
- A TestKit silo has no `DeepCopier<TState>`; register one before a real start, or the step fails naming the missing copier.

## State machines

Read [State machines](csharp-state-machines.md) for stored and Chronicle-backed declarations, transition order, actions and registration.

## Gotchas

- Step state is not output storage: deleted on success, moved to failed storage on failure, kept when stopped. The illustrative `ShardSink` must durably and idempotently commit before work returns success. `OnStepCompletedOrStopped` is for optional reactions; it can repeat or be bypassed by reconciliation. Propagate a failed `WriteState()` for any hook that persists job state.
- `PerformStep` gets a snapshot; mutate `State` only in callbacks.
- Do not report cancellation yourself; the framework reports a stopped step once.
- Prefer `IJobs` over the manager's generic `Start` and `GetJobsOfType`; they need every silo to know the job and request types.

## Not supported in this SDK

- Every capability in the skill catalog is available in C#.
