<!-- cratis-ai-managed: skills/cratis-choreography-run-workflow/references/csharp-chronicle.md -->
# Workflows on Chronicle in C#

## Contents

- Keep the journal in Chronicle
- Choose a trigger
- Start on an event
- Start on a schedule
- Start from a state machine
- Resume with a signal
- Look at runs

Reference `Cratis.Choreography.Chronicle` next to `Cratis.Choreography`. Names such as `OrderPlaced`, `OrderStateMachine`, `WorkflowNotAdmitted` and `orders.fulfil` are illustrative. Graphs, performers, definitions and starting from code are in `csharp.md`.

## Keep the journal in Chronicle

Add the Chronicle journal to the silo, in a host that already connects to Chronicle and hosts Choreography with workflows on:

```csharp
using Cratis.Choreography.Chronicle.Hosting;
using Cratis.Choreography.Hosting;
using Cratis.Choreography.Workflows;
using Cratis.Chronicle;

builder.AddCratisChoreography(new CratisChoreographyOptions
{
    Workflows = true,
    ConfigureWorkflows = workflows => workflows.Scopes.Add(WorkflowScope.Default.Value)
});
builder.Host.UseOrleans(silo => silo.AddEventSourcedWorkflows(options =>
{
    options.EventStore = "orders";
    options.NamespaceFor = scope =>
        scope == WorkflowScope.Default ? EventStoreNamespaceName.Default : new EventStoreNamespaceName(scope.Value);
    options.ScopeFor = @namespace =>
        @namespace == EventStoreNamespaceName.Default ? WorkflowScope.Default : new WorkflowScope(@namespace.Value);
}));
```

- `AddEventSourcedWorkflows` adds the workflow engine and replaces its journal with Chronicle's. Each run is an event source; its facts are appended to the event log and replayed when the run is activated.
- It registers with the Chronicle client: the run facts as event types, the run listing and open waits as read models, and one reactor per declared event trigger. Add it before the Chronicle client is first resolved.
- The runs need no grain storage, but the engine still keeps a small run index in the grain storage provider named `workflows` (`WellKnownGrainStorageProviders.Workflows`). `Workflows = true` on the Choreography host registers it.
- `AddEventSourcedWorkflows` configures only `EventSourcedWorkflowsOptions`. Set `WorkflowsOptions` through `CratisChoreographyOptions.ConfigureWorkflows`.
- `Scopes` names the scopes the engine looks in for waiting runs after a full restart; it knows none by itself, and the default scope is not added for you. The sample names the default scope, which is enough when every run is in the default namespace. When runs live in more namespaces, name the scope of every one, or register an `IWorkflowScopeSource` that returns them: see Scopes and tenants in `csharp.md`. A run waiting on a timer in a scope that is not named is never woken.
- There is also an `IServiceCollection` overload: `builder.Services.AddEventSourcedWorkflows(...)`.

| Option | Default | Meaning |
| --- | --- | --- |
| `EventStore` | `Default` | The event store the facts are appended to |
| `NamespaceFor` | the scope's value | Maps a `WorkflowScope` onto an event store namespace |
| `ScopeFor` | the namespace's value | Maps a namespace back onto a scope |
| `ReadModels` | `true` | Maintain the run listing and the open waits |
| `OnEvent<TEvent>(...)` | none | Declare an event that admits a run |
| `Schedule(...)` | none | Declare a schedule that starts a run |

The default mapping uses the scope's value as the namespace name and the reverse, exactly as written. `WorkflowScope.Default` is `default` while Chronicle's default namespace is `Default`, so with the default mapping they are two different scopes: a run started from an event in the `Default` namespace is not found under `WorkflowScope.Default`. Either map the two onto each other in both functions, as the sample does, or never hardcode a scope and always take it from the namespace through `ScopeFor`. Set both functions whenever namespace names differ from scope values.

The node work of a run is started as jobs in the event store and in the namespace its scope maps to; `WorkflowsOptions.JobsScope` is not used.

## Choose a trigger

| Trigger | How |
| --- | --- |
| From code | `IWorkflows.Start(...)` |
| When an event is appended | `options.OnEvent<TEvent>(workflow, (@event, context) => trigger)`; returning `null` skips the event |
| When a state machine enters a state | `this.StartWorkflow(workflow)` from the state's `OnEnter` |
| On a schedule | `options.Schedule(new WorkflowSchedule(name, scope, workflow, cron))` |

These start runs. A signal does not start a run; it resumes one that is waiting. For every starting trigger, the deduplication key decides whether a run is started again, and the definition's subject kind must equal the trigger's.

## Start on an event

Prefer this to writing your own reactor that calls `IWorkflows.Start`: the reactor is registered for you and the event's namespace becomes the run's scope through `ScopeFor`.

```csharp
using Cratis.Choreography.Workflows;
using Cratis.Choreography.Workflows.Contracts;
using Cratis.Choreography.Workflows.Triggers;

options.OnEvent<OrderPlaced>("orders.fulfil", (@event, context) => new WorkflowTrigger(
    WorkflowTriggerKind.Manual,
    "orders-events",
    $"order-placed:{context.SequenceNumber.Value}",
    new("order", @event.OrderId),
    WorkflowContractReference.Any,
    "{}",
    [],
    @event.OrderId,
    WorkflowCausationKey.None,
    WorkflowActor.System,
    context.Occurred));
```

- Derive the deduplication key from the event, so a redelivered or replayed event finds its run instead of starting another.
- The eighth argument is the correlation key. A later signal reaches the run through it.
- The engine records the trigger kind in the run's history and does not act on it.

## Start on a schedule

```csharp
using Cratis.Choreography.Chronicle.Workflows;

options.Schedule(new WorkflowSchedule(
    "nightly-reconcile", WorkflowScope.Default, "orders.reconcile", CronExpression.Parse("0 6 * * 1-5")));
```

- A cron expression has five space-separated fields, evaluated in UTC: minute, hour, day of month, month and day of week (0-6, with 7 also Sunday). A field is `*`, a number, a range `a-b`, a step `*/n`, `a-b/n` or `a/n` (from `a` to the end of the field's range), or a comma-separated list of those. Names such as `MON` are not supported. The wrong number of fields, text that is not a number, a value outside the field's range or a step below one throws `InvalidCronExpression`; a number too large for an integer throws `OverflowException` instead.
- The schedule names its scope. `WorkflowScope.Default` here relies on the mapping shown under Keep the journal in Chronicle.
- The run's subject kind is `schedule`, so the workflow's definition must use `schedule` as its subject kind.
- The deduplication key is the schedule name and the minute it fell due, so several silos admit one run between them.
- Minutes that fell due while no silo was running are started when the first one is, up to ten minutes back. Older ones are skipped.

## Start from a state machine

```csharp
using Cratis.Choreography.Chronicle.Workflows;
using Cratis.Choreography.StateMachines;

public class Approved : State<OrderModel>
{
    public override async Task<OrderModel> OnEnter(OrderModel state)
    {
        var admission = await this.StartWorkflow("orders.after-approval");
        if (!admission.Admitted)
        {
            throw new WorkflowNotAdmitted(admission.Run, admission.Rejections);
        }

        return state;
    }
}
```

- The machine's type name is the subject kind, so the definition's `Subject` must be exactly that name: `"OrderStateMachine"` when the machine is `OrderStateMachine`. A definition written for another trigger, such as `orders.fulfil` with the subject `order`, is refused; give the hook a workflow whose definition has the machine's type name as its subject. The machine's key is the subject id and the run's correlation.
- `StartWorkflow` returns the admission. Check `Admitted` every time and decide in the state what a refusal means; the sample throws. Never discard the result: a refused admission starts nothing.
- The default deduplication key is the machine type, the state and the machine's key: entering the state again finds the first run. Pass `deduplication` with a key that is distinct for every entry that should start a new run. `payload` and `scope` are optional.
- For an event-sourced state machine started without a `scope` argument, the subject id and correlation are the event source id, and the scope comes from the machine's namespace through `ScopeFor`. Passing `scope` switches that off: the subject id and correlation are then the machine's full key. A machine that is not event sourced uses the default scope unless you pass one.
- A state whose machine is not a grain throws `StateMachineIsNotAGrain`.

## Resume with a signal

A `Wait` node of kind `signal` holds the run until a signal arrives with the matching correlation and contract. Raise it from the code that learns the awaited thing happened, for example a reactor on the event:

```csharp
using Cratis.Choreography.Chronicle.Workflows;
using Cratis.Choreography.Workflows.Contracts;

var scope = options.Value.ScopeFor(context.Namespace);
var found = await signals.Signal(
    scope, orderId, new WorkflowContractReference("payment-received", 1), "{}", "payments");
```

- `signals` is the injected `IWorkflowSignals`, `options` the injected `IOptions<EventSourcedWorkflowsOptions>` and `context` the reactor's `EventContext`.
- The scope must be the one the run was started in. A run started by an event trigger got its scope from the event's namespace through `ScopeFor`; derive the signal's scope the same way.
- It resolves, through the `resumed` outlet, every open signal wait in the scope whose correlation equals the one given and whose contract equals the one given or is `WorkflowContractReference.Any`.
- It returns how many matching waits it found in the read model and tried to resolve. That is not a count of resumed runs: a wait that has since closed, or a payload that is not valid JSON of at most 32 KiB, resolves nothing and is still counted. Do not treat a positive number as confirmation; read the run's snapshot.
- The waits are found in the open-waits read model, which can lag the run. A signal raised before its wait is visible there resolves nothing and is not remembered. A return value of zero means no wait was found; decide in the caller what that means for the process.
- Signals need `ReadModels` on.

## Look at runs

- The `WorkflowRun` read model lists each run's id, workflow, version, subject, correlation, status and activity times. The `OpenWorkflowWait` read model lists the waits that are open. Both are in `Cratis.Choreography.Chronicle.Workflows.Listing` and can lag; use them for screens.
- The run stays authoritative: `IWorkflows.GetRun(scope, run).GetSnapshot()` answers from the journal.
- The run's own events in the event log show every step it took, in order.
