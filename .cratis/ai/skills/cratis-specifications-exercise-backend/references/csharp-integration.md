<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-integration.md -->
# Prove C# discovery, persistence or delivery against a running store

## Contents

- Choose proof per artifact
- Set up the fixture
- Fixture and context members
- Wait for the store
- Through the HTTP host

Names are illustrative; the application's own domain language replaces them.

## Choose proof per artifact

| Artifact | What to exercise | What must be distinct |
| --- | --- | --- |
| Command | Call a consequential decision directly; exercise the real command pipeline once for the accepted path. | One refused path per applicable pre-handler gate: authorization, validation and a refusing `Provide()`. Assert the specific reason and no append (see Command result assertions). |
| Constraint | Run the actual constraint in `EventScenario`. | Pair the violating input with the nearest non-violation; assert that the second case actually appends. |
| Projection with a child join | Run the real definition in `ReadModelScenario<TReadModel>`. | Exercise the join with matching siblings and assert child-key isolation, not just a different root. |

Append contracts belong in an event scenario, projected rows in a read-model scenario and reactor effects in a reactor scenario (see those sections). Use a running store only for what those cannot show.

## Set up the fixture

Use the xUnit fixtures from `Cratis.Chronicle.XUnit.Integration.v3`; a project on the xUnit 2 packages uses `Cratis.Chronicle.XUnit.Integration`, which has the same API. The fixtures are not in `Cratis.Chronicle.Testing`.

- `ChronicleInProcessFixture` hosts the kernel in the test process with MongoDB in a container. Start with it.
- `ChronicleOutOfProcessFixture` runs the kernel in a separate container. Use it when the promise depends on the kernel being a separate process.
- `ChronicleOrleansFixture` exists for testing Chronicle's own internals. Application specs use one of the two fixtures above.
- Register a consumer-owned xUnit collection: for an in-process suite, define `ChronicleCollection : ICollectionFixture<ChronicleInProcessFixture>` with `[CollectionDefinition(Name)]`, where `Name` is a constant unique to the collection. Put `[Collection(ChronicleCollection.Name)]` on the spec class. If using a custom fixture, register that type instead.
- `UsesPerContextMongoDBHost` defaults to `false`. Override it on a collection fixture derived from `ChronicleInProcessFixture` and register that fixture for the collection; every context in that collection then gets a fresh host and unique database prefix. The default storage configuration applies the prefix. If the client fixture overrides `GetStorageConfigurator`, pass its `DatabaseNamePrefix` to `WithMongoDB` as `databaseNamePrefix` so contexts do not share storage. One host per context adds startup cost; the switch does not isolate out-of-process or remote kernels.
- A context's `EventTypes`, `Reactors` and other artifact overrides need no extra isolation: the shared in-process host switches to the current context's lists and rediscovers them. `ChronicleOptions.ExplicitArtifacts` is different. Configure it before the fixture host starts: a store snapshots it when the store is created, and by default every class deriving from the same closed `ChronicleClientFixture<TChronicleFixture>` shares one host, so a store that host already created ignores later changes. Another context class over the same `TChronicleFixture` argument is not enough. To give a context different `ExplicitArtifacts`, close the client fixture over a different `TChronicleFixture` type, or run it in a collection whose fixture overrides `UsesPerContextMongoDBHost => true`; a store created on a new host takes its own snapshot.

A spec has two classes. The context derives from the integration `Specification<TFixture>(fixture)`, overrides `EventTypes` and `Reactors` to name what it registers, and arranges and acts once. The spec class derives from `Given<TContext>`, which hands it that initialized context as `Context`; its facts only assert.

```csharp
public class a_held_parcel(ChronicleInProcessFixture fixture) : Specification<ChronicleInProcessFixture>(fixture)
{
    public readonly EventSourceId ParcelId = EventSourceId.New();
    public IEventAppendCollection Appends = null!;

    public override IEnumerable<Type> EventTypes => [typeof(ParcelHeld), typeof(PickupScheduled)];
    public override IEnumerable<Type> Reactors => [typeof(PickupReactor)];

    async Task Because()
    {
        await EventStore.Reactors.GetHandlerFor<PickupReactor>().WaitTillActive();

        Appends = StartCollectingAppends();
        await EventStore.EventLog.Append(ParcelId, new ParcelHeld("depot-4"));
        await Appends.WaitForCount(2);
    }

    void Destroy() => Appends?.Dispose();
}

[Collection(ChronicleCollection.Name)]
public class when_holding_a_parcel(a_held_parcel context) : Given<a_held_parcel>(context)
{
    [Fact] void should_schedule_a_pickup() => Context.Appends.All
        .Single(_ => _.Event.Content is PickupScheduled && _.Event.Context.EventSourceId == Context.ParcelId)
        .ShouldHaveEvent<PickupScheduled>(e => e.Depot.ShouldEqual("depot-4"));
}
```

- `Establish`, `Because` and `Destroy` are found by name on the context and its base classes, base first, and may return `void` or `Task`. The context is created, run and disposed once per spec class.
- Members the facts read must be public on the context.

- Call `StartCollectingAppends()` immediately before the act, so earlier events are not captured, and dispose the collection.
- `WaitForCount(count[, timeout])` waits for the follow-up appends and throws `TimeoutException` after the default timeout. Wait on it, on `WaitForCompletion()` or on a wait below, never on a delay.
- The collection sees only `EventLog.Append` and `AppendMany` calls through the client under test, including those of a reactor in that client that appends directly or executes a command through `ICommandPipeline`. It never sees appends made by another client or process, even against the same event store, so `WaitForCount` times out for them.
- When another process may run the reactor, prove the follow-up from the stored log instead. Read it with `EventStore.EventLog.GetForEventSourceIdAndEventTypes(ParcelId, [EventStore.EventTypes.GetEventTypeFor(typeof(PickupScheduled))])`. To wait without a delay, subscribe to `EventStoreForNamespaceDatabase.Changes` before the act and complete a `TaskCompletionSource` only when that read returns the follow-up: `Changes` reports every write in the namespace database, not just the follow-up. Await the signal under a timeout, then read the log once more and assert the content; the change stream starts in the background and can miss an early write. A successful command result never proves that a reactor's follow-up was appended.
- The collection records appends in the order they are reported, which is not guaranteed to be sequence order: a reactor's follow-up can be recorded before the append that triggered it. After the wait, pick the append to assert from `All` by event type and event source (here the reactor appends to the parcel's source), never by position or `Last`.
- Assert a collected append with `ShouldHaveEvent<PickupScheduled>(e => e.Depot.ShouldEqual("depot-4"))` and `ShouldBeSuccessful()`.
- To act through the application's HTTP surface, call `await client.ExecuteCommand(route, command)` on the fixture's `HttpClient` and assert the returned `CommandResult`.

When the repository keeps specs inside the application assembly, follow its convention for keeping them out of release builds ([csharp-colocated.md](csharp-colocated.md)). A dedicated spec project needs no such exclusion.

## Fixture and context members

| Member | Use |
| --- | --- |
| `Specification<TFixture>(fixture)` | Context base hosting the application's client in process |
| `Specification<TFixture, TFactory, TStartup>(fixture)` | Context base that hosts the application through its own web application factory and startup |
| `Given<TSetup>` with `Context` | Share one initialized context class across spec classes as an xUnit class fixture |
| `AutoDiscoverArtifacts` | `true` by default; override to `false` and list artifacts explicitly. This turns off assembly discovery only: explicit nominations and automatic client registration stay. `ChronicleOptions.AutoDiscoverAndRegister = false` is a different switch, which leaves both discovery and registration to the caller |
| `EventTypes`, `EventSources`, `EventTypeMigrators`, `EventSeeders` | Override to name the event artifacts this context registers |
| `Projections`, `ModelBoundProjections`, `Reducers` | Read-model artifacts |
| `GraphElements`, `GraphProjections`, `GraphViews` | Graph artifacts |
| `Reactors`, `ReadModelReactors`, `ReactorMiddlewares` | Reaction artifacts |
| `ConstraintTypes`, `UniqueConstraints`, `UniqueEventTypeConstraints`, `RemoveConstraintEventTypes` | Constraint artifacts |
| `ComplianceForTypesProviders`, `ComplianceForPropertiesProviders`, `AdditionalEventInformationProviders` | Compliance and metadata providers |
| `EventStore`, `ChronicleClient`, `Services` | The connected client and the host's services |
| `EventStoreDatabase`, `EventStoreForNamespaceDatabase`, `ReadModelsDatabase` | Direct database access to assert what was persisted |
| `StartCollectingAppends()` | Returns a collection with `All`, `Last` (the most recently recorded append, not necessarily the highest sequence number), `WaitForCount(count, timeout)` and `Dispose()` |
| `CreateClient()` | An `HttpClient` against the hosted application; overloads take client options and a handler |
| `ConfigureServices(services)` | Override on a `Specification<TFixture>` context to register or replace services in the host, such as a fake for an external dependency |
| `ConfigureMongoDB(builder)` | Override on a `Specification<TFixture>` context to adjust the application's MongoDB setup |
| `[ExcludeFromFixtureDiscovery]` | On an artifact class in the spec assembly: auto-discovery skips it, so only a context that lists it registers it. Use it for an artifact that deliberately shares its identity with another |
| `ChronicleFixture` | The collection fixture itself: `RestartMongoDBAsync()` restarts the database to prove reconnection, `RemoveAllDatabases()` clears it |

Edge cases, each an override on the context:

- `protected override bool ShouldBootstrap => <stable condition>;`: return `false` to skip the context's setup, act and cleanup for a suite tier that is switched off. It is `protected`, unlike the `public` artifact lists, so `public override` does not compile. The collection fixture still starts its container; to avoid that, do not register the collection.
- `ConfigureHostServices` and `AdditionalHostConfiguration`: services and configuration keys for the in-process kernel rather than the application, for example a naming policy or a sink connection.
- On a `Specification<TFixture>` context, `GetStorageConfigurator`, `GetStorageHostConfiguration`, `GetDefaultSinkTypeId` and `WipeInProcessStorage`: run the in-process kernel on storage other than MongoDB.

`EventStoreDatabase`, `EventStoreForNamespaceDatabase` and `ReadModelsDatabase` each expose `Database` (the `IMongoDatabase`) and `Changes` (an observable of the database's change stream). The event store is named `testing`.

Collected appends accept the append-result assertions of an event scenario, plus `ShouldHaveEvent<T>(e => ...)` and `ShouldBeForEventSource(id)`.

The context also asserts and mutates the stored event log directly (namespace `Cratis.Chronicle.XUnit.Integration.Events`). They are extension methods on the context, so call them with `this.` and await them:

| Call | Use |
| --- | --- |
| `await this.ShouldHaveAppendedEvent<TEvent>(sequenceNumber, eventSourceId, e => ...)` | The event stored at that sequence number has that type and source; the callback asserts its content |
| `await this.ShouldHaveTailSequenceNumber(number)` / `ShouldHaveNextSequenceNumber(number)` | The event log's last used / next free sequence number |
| `await this.ReviseEvent(sequenceNumber, revisedEvent)` | Replace the content of a stored event, to prove how the application reacts to a revision. `revisedEvent` must be the same event type as the stored event; a revision cannot change the type |
| `await this.RedactEvent(sequenceNumber, reason)` / `RedactEventsForEventSource(eventSourceId, reason, eventTypes)` | Redact one event, or a source's events (optionally only the listed event types) |

This `ShouldHaveAppendedEvent` takes a sequence number, a source and an asserting callback. The command scenario's assertion of the same name takes `<TCommand, TEvent>`, a source and a predicate; the two are not interchangeable. The revise and redact calls return once the kernel has applied the change to the event log, and throw `InvalidOperationException` when the kernel rejects or fails it, or `TimeoutException` when it is not acknowledged in time. Returning does not mean the affected projections, reducers and reactors have finished replaying. Before asserting a read model or another downstream effect, await that replay separately with a job wait from [Wait for the store](#wait-for-the-store) or a signal the spec owns.

The in-process fixture's MongoDB image can be replaced with the `CHRONICLE_MONGODB_IMAGE` environment variable. Derive from `ChronicleOutOfProcessFixture` and override `ConfigureImage` to change the kernel container. Setting `CHRONICLE_BACKUP_ENABLED=true` dumps the database to a `backups` folder as each context is disposed, for inspecting a failure afterwards.

Failures raised by the fixtures themselves:

- A container that cannot be started: the fixture retries only a start the container runtime rejects with an API error or that times out; any other start failure surfaces at once as its own exception. When the retries are exhausted it throws `InvalidOperationException` naming the image and the number of attempts. The exit code and the last container log lines are included only when they could be read, and a failure to rebuild the container between attempts surfaces the original start exception instead. It is an environment fault: check the container runtime and that message first; do not treat it as a spec timeout.
- `InvalidWebApplicationFactory`: the factory given to `Specification<TFixture, TFactory, TStartup>` lacks a public constructor taking exactly `(IChronicleSetupFixture fixture, ContentRoot contentRoot)`. Derive the factory from `ChronicleWebApplicationFactory<TStartup>` and declare that constructor with those two parameters only, whatever the exception text lists.
- `ContentRootNotFound`: no project file exists at or above the test assembly.
- `KernelProcessExited`: the kernel container stopped. The stock fixtures above do not raise it; it only comes from a fixture that monitors its kernel container. Every later context then reports the same failure: read its exit code and markers, fix the cause, rerun.

## Wait for the store

Use `await appendResult.WaitForCompletion()` from `Cratis.Chronicle.Observation` after checking that the append succeeded. It waits for the observers affected by the appended event types, not every observer in the store. Require `IsSuccess` and `!TimedOut` on the completion result; use `FailedPartitions` and `OutstandingObservers` to diagnose a failure. A deadline returns an unsuccessful result with `TimedOut`, rather than throwing. An append that never reached the log can complete trivially, and an in-process append that reached the log without an observer surface throws `CannotWaitForObserverCompletion`. Neither proves delivery.

The append wait and SDK observer waits below accept a `timeout`; the default is five seconds, overridden by `CHRONICLE_TEST_TIMEOUT_SECONDS`, and unlimited with a debugger attached. Fixture and handler waits are separate APIs, not append completion results: for example, `WaitForCount` throws `TimeoutException` when its deadline expires.

| Wait | Use |
| --- | --- |
| `await handler.WaitTillActive()` | A projection, reducer or reactor handler is active, before the act; reducer and reactor handlers also have `WaitTillActiveAndGetState()` |
| `await handler.WaitTillSubscribed()` | The handler is subscribed |
| `await handler.WaitTillReachesEventSequenceNumber(number)` | The handler has processed up to that position |
| `await handler.WaitForState(runningState)` | The observer reaches that `ObserverRunningState`; reducer and reactor handlers also have `WaitForStateAndGetState(runningState)` |
| `await handler.WaitForThereToBeFailedPartitions()` | A failure is the expected outcome; returns the failed partitions |
| `await EventStore.Reactors.WaitForHandlerById(reactorId)` | A reactor declared without a class is registered |
| `await EventStore.WaitForRegistration()` | The client's artifacts are registered with the kernel |
| A signal the spec owns | Nothing above fits: have the code that observes the effect release a `SemaphoreSlim` or complete a `TaskCompletionSource`, and await it under a timeout. Never poll |
| `await jobs.WaitForJobsToDrainSuccessfully()`, `WaitForThereToBeJobs()`, `WaitForThereToBeNoJobs()`, `WaitTillJobProgressCompleted(jobId)` | A replay or other kernel job has run |

## Through the HTTP host

Extensions on the `HttpClient` from `CreateClient()`:

| Call | Returns |
| --- | --- |
| `ExecuteCommand(route, command)` | `CommandResult<object>?` |
| `ExecuteCommand<TCommand, TResult>(route, command)` | `CommandResult<TResult>?` |
| `Post(route, body)` | The raw `HttpResponseMessage` |
| `ExecuteQuery<TData>(route)` | `QueryResult?` |
| `DoQuery(route)` | The raw `HttpResponseMessage` |
| `Observe<T>(route)` | An `ISubject<T>` over the observable query |

This is the place to prove JSON binding and transport, which a scenario's typed arguments skip.
