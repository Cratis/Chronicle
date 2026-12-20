<!-- cratis-ai-managed: skills/cratis-choreography-run-workflow/references/csharp.md -->
# Workflows in C#

## Contents

- Packages
- Define the graph
- Node configuration
- Outlets and failures
- Perform a capability
- Send a command from a node
- Supply the definition
- Host the engine
- Start a run
- Follow, approve and cancel a run
- Scopes and tenants
- Test a workflow

Choreography is for Cratis's own Orleans-based services; an application does not use it. Names such as `OrderWorkflows`, `ReserveStock`, `Ship`, `IStockService` and `ITenantCatalog` are illustrative.

## Packages

| You need | Package |
| --- | --- |
| The engine, performers, definitions, hosting | `Cratis.Choreography` |
| The journal in Chronicle, event triggers, schedules, signals | add `Cratis.Choreography.Chronicle` |
| A node that executes an Arc command through `Execute<TCommand>` | add `Cratis.Choreography.Arc` |

Namespaces are `Cratis.Choreography.Workflows` and its children `Graphs`, `Adapters`, `Definitions`, `Contracts`, `Triggers`, `Runs` and `Waits`; hosting is in `Cratis.Choreography.Hosting`.

## Define the graph

A `WorkflowGraph` is a list of nodes and a list of edges. A node is `WorkflowNode(Id, Kind, Capability, Configuration, Outlets, Policy)`; an edge is `WorkflowEdge(From, Outlet, To)`. The outlets are the ones you declare; the engine does not derive them from the kind.

```csharp
using Cratis.Choreography.Workflows.Graphs;

var retrying = new WorkflowNodePolicy(
    MaxAttempts: 3,
    AttemptTimeout: TimeSpan.FromMinutes(1),
    RetryDelay: TimeSpan.FromSeconds(10),
    MaxVisits: 1);

var graph = new WorkflowGraph(
    [
        new("start", WorkflowNodeKind.Trigger, new("manual", 1), WorkflowNodeConfiguration.Empty, ["next"], WorkflowNodePolicy.Default),
        new("reserve", WorkflowNodeKind.Action, new("orders.reserve-stock", 1), WorkflowNodeConfiguration.Empty, ["next", "failed"], retrying),
        new("review", WorkflowNodeKind.Approval, new("engine.approval", 1),
            """{"expiresAfter":"2.00:00:00"}""", ["approved", "rejected", "expired"], WorkflowNodePolicy.Default),
        new("ship", WorkflowNodeKind.Action, new("orders.ship", 1), WorkflowNodeConfiguration.Empty, ["next"], retrying),
        new("release", WorkflowNodeKind.Action, new("orders.release-stock", 1), WorkflowNodeConfiguration.Empty, ["next"], retrying)
    ],
    [
        new("start", "next", "reserve"),
        new("reserve", "next", "review"),
        new("review", "approved", "ship"),
        new("review", "rejected", "release"),
        new("review", "expired", "release")
    ]);
```

- The capability of a `Trigger`, `Wait`, `Approval`, `ForEach` or `Join` node is never looked up; give it a descriptive name. Only `Action` and `Decision` capabilities need a performer.
- `WorkflowNodePolicy.Default` is one attempt of at most ten minutes, a 30 second retry delay and one visit.
- A node on a cycle needs `MaxVisits` above 1, or the graph is refused.
- A run is admitted only when the graph is sound. It is refused for: no trigger, more than one trigger, a duplicate node, an edge to an unknown node, an edge through an undeclared outlet, a `ForEach` without exactly one `Join`, a nested `ForEach`, an unbounded cycle, or a `Wait`, `ForEach` or `Join` node whose configuration cannot be read as that kind's. The configuration of the other kinds is not checked.

## Node configuration

Configuration is JSON text with camelCase property names. A `TimeSpan` is written `[d.]hh:mm:ss`. It never holds a secret.

| Node | Property | Meaning |
| --- | --- | --- |
| `Wait` | `kind` | `signal` or `timer` |
| `Wait` | `after` | How long a timer waits |
| `Wait` | `expiresAfter` | How long a signal wait stays open before it expires; zero waits forever |
| `Wait` | `signal` | The contract a signal wait accepts, `{"id":"payment-received","version":1}`; default is any |
| `Approval` | `expiresAfter` | How long the approval stays open before it expires; zero waits forever |
| `ForEach` | `itemsFrom` | The node whose output holds the items |
| `ForEach` | `itemsProperty` | The property of that output holding the list |
| `ForEach` | `maxParallelism` | How many action and decision executions across the branches of this `ForEach` may be scheduled or awaiting a retry at once. It does not limit how many branches are open or waiting |
| `Join` | `forEach` | The `ForEach` it joins |
| `Join` | `mode` | `all`, `any` or `atLeast` |
| `Join` | `threshold` | How many branches must succeed for `atLeast` |

```csharp
new("await-payment", WorkflowNodeKind.Wait, new("orders.await-payment", 1),
    """{"kind":"signal","expiresAfter":"1.00:00:00","signal":{"id":"payment-received","version":1}}""",
    ["resumed", "expired"], WorkflowNodePolicy.Default),
new("cool-off", WorkflowNodeKind.Wait, new("orders.cool-off", 1),
    """{"kind":"timer","after":"1.00:00:00"}""", ["elapsed"], WorkflowNodePolicy.Default),
new("per-line", WorkflowNodeKind.ForEach, new("engine.for-each", 1),
    """{"itemsFrom":"load-lines","itemsProperty":"lines","maxParallelism":4}""", ["each"], WorkflowNodePolicy.Default),
new("all-shipped", WorkflowNodeKind.Join, new("engine.join", 1),
    """{"forEach":"per-line","mode":"all"}""", ["completed", "partial"], WorkflowNodePolicy.Default)
```

Every item in a `ForEach` list must be an object with a unique, non-empty string `key`; the key names the branch. A join's output holds each branch's `key`, `status`, `outlet` and `output`. A skipped branch counts as succeeded for a join.

## Outlets and failures

| Outlet | Taken |
| --- | --- |
| `next` | As the ordinary way on |
| `failed` | When a node failed for good |
| `fallback` | When a node answered with an outlet it does not declare, or unusable output, and `fallback` is connected |
| `each` | Once per item by a `ForEach` |
| `completed` | By a join whose mode was satisfied |
| `partial` | By a join whose mode was not satisfied once every branch had ended |
| `resumed` | By a signal wait that was resumed |
| `elapsed` | By a timer wait once its time has come |
| `expired` | By a signal or approval wait that ran out of time |
| `approved` / `rejected` | By an approval that was given or refused |
| `cancelled` | By a signal wait that was called off |

| Failure | Cause | Retried | Routed through |
| --- | --- | --- | --- |
| `Error` | The performer reported a failure or threw | While attempts remain | `failed` |
| `TimedOut` | The attempt ran past `AttemptTimeout` | While attempts remain | `failed` |
| `InvalidOutlet` | The performer answered with an undeclared outlet | No | `fallback`, else `failed` |
| `InvalidOutput` | Output was not JSON, too large or not the shape needed | No | `fallback`, else `failed` |
| `PerformerMissing` | No performer provides the capability | No | `failed` |
| `VisitLimitExceeded` | The node was reached more often than `MaxVisits` | No | Nothing |

A failure with no connected outlet fails the run in the root branch; in a `ForEach` branch it only ends the branch.

## Perform a capability

A performer implements `IWorkflowNodePerformer`. Dependencies come from the container. Performers are discovered; do not register them. Two performers for the same capability and version throw `MoreThanOneWorkflowNodePerformer`.

```csharp
using Cratis.Choreography.Workflows.Adapters;
using Cratis.Choreography.Workflows.Graphs;

public class ReserveStock(IStockService stock) : IWorkflowNodePerformer
{
    public CapabilityReference Capability => new("orders.reserve-stock", 1);

    public async Task<WorkflowNodeOutcome> Perform(WorkflowNodeInvocation invocation, CancellationToken cancellationToken)
    {
        var reserved = await stock.Reserve(
            invocation.Input.Value, invocation.Run.Scope.Value, invocation.IdempotencyKey.Value, cancellationToken);
        return reserved
            ? WorkflowNodeOutcome.Succeeded("next", """{"reserved":true}""")
            : WorkflowNodeOutcome.Failed("no stock");
    }
}
```

- `invocation.Input` is JSON: `{ "trigger": { "payload", "subject": { "kind", "id" }, "correlation" }, "nodes": { "<node id>": <output> }, "item": <current ForEach item> }`. `nodes` holds, for each node, the output of its latest successful visit in the current branch, or else in the root branch. A branch never sees the output of a sibling branch.
- `invocation.IdempotencyKey` is the same for every attempt of one node execution. It is derived from the workflow, the trigger's deduplication key and the node execution, not from the scope, so the same workflow and trigger key in two scopes give the same key. Pass the receiver both `invocation.Run.Scope` and the key, and deduplicate there on the pair; a receiver that is already separate per tenant needs the key only.

| Outcome | Meaning |
| --- | --- |
| `WorkflowNodeOutcome.Succeeded(outlet, output)` | Leaves through an outlet the node declares. The output is optional JSON of at most 32 KiB |
| `WorkflowNodeOutcome.Failed(reason)` | The attempt failed; retried while attempts remain |
| `WorkflowNodeOutcome.Skipped(reason)` | The branch ends there; not a failure |
| `WorkflowNodeOutcome.Ambiguous(reason)` | The effect may or may not have happened. Never retried; the run ends `ReconciliationRequired`. In the root branch a person settles it with `IWorkflowRun.Reconcile`. Never return it from a node inside a `ForEach`: that execution cannot be reconciled |
| `WorkflowNodeOutcome.Suspended(key, expiresAfter)` | Edge case: the work was accepted and the answer arrives later. The node waits until it is completed by that key or expires through `expired` |

A decision node is performed the same way: its performer returns `Succeeded` with one of the node's own outlets.

## Send a command from a node

To run an Arc command as the node's work, derive from `ActionNodePerformer` and describe the actions. The command runs through the Arc command pipeline resolved from the host's services.

```csharp
using System.Text.Json;
using Cratis.Choreography.Actions;
using Cratis.Choreography.Arc.Actions;
using Cratis.Choreography.Workflows.Adapters;
using Cratis.Choreography.Workflows.Graphs;

public class ShipOrder(IServiceProvider services) : ActionNodePerformer(services)
{
    public override CapabilityReference Capability => new("orders.ship", 1);

    protected override void Define(ActionsBuilder actions) => actions
        .Execute(context => new Ship(OrderIdFrom(context.Input)));

    static string OrderIdFrom(string input)
    {
        using var document = JsonDocument.Parse(input);
        return document.RootElement.GetProperty("trigger").GetProperty("subject").GetProperty("id").GetString()!;
    }
}
```

- `Execute(context => new Ship(...))` builds the command from the action context; use it for a command that is a record. For a command class with a default constructor, `Execute<TCommand>((command, context) => ...)` creates it and lets you populate it.
- `context.Input` is the node's input JSON as a string, in the shape shown under Perform a capability. Parse the identifiers you need from it.
- The node succeeds through `next` when the command succeeds; override `SuccessOutlet` to choose another outlet. A command that is not authorized, not valid or that throws fails the attempt, and the node's policy applies.
- The action context carries the input and the run's identity, not the idempotency key. A command sent this way must itself be safe to repeat: when the operation was already applied, the command succeeds without applying it again. A command that rejects the repeat fails the attempt, and so the node, although the work was done. When the receiver needs the key to recognise the repeat or to return the original result, implement `IWorkflowNodePerformer` directly.

## Supply the definition

A definition source implements `IWorkflowDefinitions`. Sources are discovered; do not register them.

```csharp
using Cratis.Choreography.Workflows;
using Cratis.Choreography.Workflows.Definitions;
using Cratis.Choreography.Workflows.Graphs;

public class OrderWorkflows : IWorkflowDefinitions
{
    public const string FulfilOrder = "orders.fulfil";

    static readonly WorkflowDefinitionSnapshot _fulfilOrder = new(
        Workflow: FulfilOrder,
        Area: "orders",
        Version: 1,
        Subject: "order",
        Graph: new WorkflowGraph(Nodes: [ /* ... */ ], Edges: [ /* ... */ ]),
        CatalogVersion: "1",
        Capabilities: []);

    public bool Owns(WorkflowKey workflow) => workflow.Workflow.Value == FulfilOrder;

    public Task<WorkflowDefinitionSnapshot?> GetActive(WorkflowKey workflow) =>
        Task.FromResult<WorkflowDefinitionSnapshot?>(_fulfilOrder);
}
```

- `Subject` is the subject kind the workflow is about. A trigger with another subject kind is rejected.
- A run pins the snapshot it was admitted with. To change a workflow, return a snapshot with a higher `Version`; runs in flight are unaffected.
- A workflow that no source owns is rejected with `NoActiveVersion`. A workflow owned by two sources throws `MoreThanOneWorkflowDefinitionSource`.

## Host the engine

Workflows are off by default. Switch them on in the Choreography host:

```csharp
using Cratis.Choreography.Hosting;

builder.AddCratisChoreography(new CratisChoreographyOptions { Workflows = true });
```

- `Workflows = true` adds the engine and the grain storage provider it needs. `IWorkflows` is registered for you.
- Node work runs as Choreography jobs. `AddCratisChoreography` hosts the job system; with durable storage also register a jobs storage, as for any job. For jobs storage and the remaining host options see `cratis-orleans-jobs`, reference `csharp.md`.
- With the default storage mode, `GrainStorageMode.MongoDB`, the journal is durable. With `GrainStorageMode.InMemory` nothing survives the process.
- On durable storage, tell the engine which scopes to look in after a restart; it knows none by itself. For a service with one scope: `ConfigureWorkflows = options => options.Scopes.Add(WorkflowScope.Default.Value)`. For tenants see Scopes and tenants.
- To keep the journal in Chronicle, add the Chronicle integration: see `csharp-chronicle.md`.

`WorkflowsOptions` are set through `CratisChoreographyOptions.ConfigureWorkflows`:

| Option | Default | Meaning |
| --- | --- | --- |
| `Scopes` | empty | Scopes the engine sweeps and recovers jobs for, besides those a scope source names and those the silo has seen |
| `WakeRunsItself` | `true` | Keep a grain timer and reminder while a retry or wait deadline is pending |
| `Sweep` | `true` | Whether the sweep runs on this silo |
| `SweepInterval` | 30 seconds | How often the sweep asks every unfinished run whether it has anything to do |
| `SweepStartupDelay` | 20 seconds | How long after start the first sweep runs |
| `IdleBeforeResume` | 15 minutes | How long a run may be idle before the sweep takes it forward from its history |
| `JobsScope` | `workflows` | The jobs scope the node work of a run is started in. Not used with the Chronicle journal, where the jobs follow the event store and the namespace the scope maps to |

Deadlines and retry times follow from recorded facts, not from in-memory timers. While a deadline or retry is pending the run keeps a grain timer and a reminder; the sweep also expires due waits and starts due retries. Reminders in the co-hosted silo are in memory and do not survive a full cluster restart; the sweep does.

## Start a run

```csharp
using System.Text.Json;
using Cratis.Choreography.Workflows;
using Cratis.Choreography.Workflows.Contracts;
using Cratis.Choreography.Workflows.Triggers;

var admission = await workflows.Start(
    WorkflowScope.Default,
    OrderWorkflows.FulfilOrder,
    new WorkflowTrigger(
        Kind: WorkflowTriggerKind.Manual,
        Source: "orders-api",
        Deduplication: $"order-{orderId}",
        Subject: new("order", orderId),
        Contract: WorkflowContractReference.Any,
        Payload: JsonSerializer.Serialize(new { orderId }),
        Evidence: [],
        Correlation: orderId,
        Causation: WorkflowCausationKey.None,
        Actor: "orders-api",
        OccurredAt: DateTimeOffset.UtcNow));
```

- `workflows` is the injected `IWorkflows`. `orderId` is a string here.
- `admission.Admitted` says whether the run was admitted, `admission.Run` is the run id and `admission.Rejections` says why not.
- `Deduplication` decides the run id together with the workflow id. In the same scope, the same key reaches the same run and starts nothing new. Every call is still checked against the active definition first, so a repeat can be rejected; another scope has its own run.
- Serialize the payload; never build the JSON by inserting values into a string. A payload that is not valid JSON is rejected.
- `Correlation` is the key that signals match on. Use the business identifier.
- The engine records `Kind` in the run's history and does not act on it.
- `Start` returns when the run is admitted, not when it has finished.

## Follow, approve and cancel a run

```csharp
var run = workflows.GetRun(WorkflowScope.Default, admission.Run);
var snapshot = await run.GetSnapshot();
// snapshot.Status, snapshot.Executions (Execution.Node, Status, Attempt, Outlet, Reason), snapshot.OpenWaits
```

- Run statuses: `Running`, `Waiting`, `Succeeded`, `Failed`, `Cancelled`, `ReconciliationRequired`.
- Node statuses: `Pending`, `Scheduled`, `Waiting`, `Succeeded`, `Failed`, `Skipped`, `Unreachable`, `Cancelled`, `ReconciliationRequired`, `RetryPending`.
- A person's decision on an approval: `await run.ResolveWait(wait, "approved", payload, actor)`, where `wait` comes from `snapshot.OpenWaits`. An approval resolves through `approved` or `rejected`. A wait can be resolved or expired only while open: whichever is recorded first wins.
- `await run.Cancel(reason)` cancels the run and its open waits. An outcome that arrives afterwards is recorded, but nothing is planned from it.
- `await run.Reconcile(execution, outcome, actor)` settles a node in the root branch that answered ambiguous and resumes the run. It does nothing for a node execution inside a `ForEach` branch and does not report that; such a run stays `ReconciliationRequired`. Read the snapshot afterwards to confirm.

## Scopes and tenants

A `WorkflowScope` is an opaque value that separates one tenant's workflows and runs from another's; `WorkflowScope.Default` is the single scope of a service without tenants. The scope is part of the run's identity, so a run cannot move to another scope.

After a full restart the sweep knows only the scopes its silo has served since, those in `WorkflowsOptions.Scopes` and those an `IWorkflowScopeSource` names. `Scopes` starts empty and the default scope is not added for you, so a run waiting on a timer in a scope nothing has touched since the restart is never woken.

- One scope: add it to `Scopes`, as shown under Host the engine.
- Tenants: register an `IWorkflowScopeSource` in the container that returns every scope.

```csharp
using Cratis.Choreography.Workflows;
using Cratis.Choreography.Workflows.Sweeping;

public class TenantScopes(ITenantCatalog tenants) : IWorkflowScopeSource
{
    public async Task<IEnumerable<WorkflowScope>> GetScopes(CancellationToken cancellationToken) =>
        (await tenants.All(cancellationToken)).Select(tenant => new WorkflowScope(tenant));
}
```

## Test a workflow

Start with the cheapest level that shows the behaviour.

| Level | Use it for |
| --- | --- |
| The performer alone, called directly with its dependencies substituted | What one capability does and which outcome it reports |
| A real silo in the test process with in-memory storage | Running a workflow end to end: admission, routing, failure paths, expiry |
| A host against durable storage | A run that survives a restart while waiting |

An in-memory host for specs:

```csharp
var builder = WebApplication.CreateBuilder();
builder.Configuration["urls"] = "http://127.0.0.1:0";
builder.AddCratisChoreography(new CratisChoreographyOptions
{
    Clustering = ClusteringMode.Localhost,
    Storage = GrainStorageMode.InMemory,
    Workflows = true
});

await using var app = builder.Build();
await app.StartAsync();

var workflows = app.Services.GetRequiredService<IWorkflows>();
```

- `CratisChoreographyOptions.Local()` gives the same clustering and storage but leaves workflows off, so write the options out.
- Localhost clustering uses the default Orleans ports, so two such silos cannot run at once on one machine. Share one silo across the specs of a test run.
- A run proceeds in the background. Poll `GetSnapshot()` under a deadline until the run reaches the expected status; never sleep a fixed time.
- Use short `after` and `expiresAfter` values in the definition under test to exercise timers and expiry.
- Assert the run status and the status of the nodes that matter, and count the effect at the receiver to prove a repeated trigger or attempt did not repeat it.
