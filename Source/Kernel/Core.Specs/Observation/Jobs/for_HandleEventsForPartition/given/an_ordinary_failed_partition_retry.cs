// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;
using Orleans.Utilities;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;
using EngineProjectionsManager = Cratis.Chronicle.Projections.Engine.IProjectionsManager;
using ProjectionGrain = Cratis.Chronicle.Projections.IProjection;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.given;

public abstract class an_ordinary_failed_partition_retry : a_performing_job_step
{
    protected static readonly EventSequenceNumber _failedAt = 10UL;
    protected static readonly EventSequenceNumber _storedPosition = 12UL;
    protected Key _partition = "some-partition";
    protected ObserverKey _observerKey;
    protected ObserverSubscription _subscription;
    protected ReadModelDefinition _readModel;
    protected IReadModel _readModelGrain;
    protected InMemorySink _sink;
    protected IProjectionObserverSubscriber _projectionDelivery;
    protected IReducerObserverSubscriber _reducerDelivery;
    protected ProjectionDefinition _projectionDefinition;
    protected EngineProjection _projection;
    protected ReducerDefinition _reducerDefinition;
    protected List<ProjectionEventContext> _handledContexts = [];

    void Establish() => _observerKey = _performState.ObserverKey;

    protected async Task PrepareProjectionRetry(Key partition, ReplayEpoch? replayEpoch = null, EventSequenceNumber? replayUpTo = null)
    {
        _projectionDelivery = Substitute.For<IProjectionObserverSubscriber>();
        _silo.AddProbe(_ => _projectionDelivery);
        await SetUpTarget(partition, ObserverType.Projection, typeof(IProjectionObserverSubscriber));

        _projectionDefinition = new(
            ProjectionOwner.Client,
            _observerKey.EventSequenceId,
            _observerKey.ObserverId,
            _readModel.Identifier,
            true,
            true,
            new JsonObject(),
            new Dictionary<EventType, FromDefinition>(),
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition>(),
            [],
            new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
            new Dictionary<EventType, RemovedWithDefinition>(),
            new Dictionary<EventType, RemovedWithJoinDefinition>());
        var projections = _storage.GetEventStore(_observerKey.EventStore).Projections;
        projections.Has(_observerKey.ObserverId).Returns(true);
        projections.Get(_observerKey.ObserverId).Returns(_projectionDefinition);
        _projection = Substitute.For<EngineProjection>();
        _projection.ReadModel.Returns(_readModel);
        _projection.Scope.Returns(ProjectionScope.Namespaced);
        _projection.IsEventSourceKeyed.Returns(true);
        _projection.Accepts(Arg.Any<EventType>()).Returns(true);
        _projectionFactory.Create(_observerKey.EventStore, _observerKey.Namespace, _projectionDefinition, _readModel).Returns(_projection);

        await PrepareRecovery(ObserverType.Projection, replayEpoch, replayUpTo);
    }

    protected async Task PrepareReducerRetry(ReplayEpoch? replayEpoch = null, EventSequenceNumber? replayUpTo = null, bool hasStoredState = true)
    {
        _reducerDelivery = Substitute.For<IReducerObserverSubscriber>();
        _silo.AddProbe(_ => _reducerDelivery);
        await SetUpTarget(_partition, ObserverType.Reducer, typeof(IReducerObserverSubscriber), hasStoredState);

        var reducerId = new ReducerId(_observerKey.ObserverId.Value);
        _reducerDefinition = new(reducerId, _observerKey.EventSequenceId, [], _readModel.Identifier, true, []);
        var reducers = _storage.GetEventStore(_observerKey.EventStore).Reducers;
        reducers.Has(reducerId).Returns(true);
        reducers.Get(reducerId).Returns(_reducerDefinition);

        await PrepareRecovery(ObserverType.Reducer, replayEpoch, replayUpTo);
    }

    protected async Task<ReducerObserverSubscriber> ActivateReducerSubscriber(ReducerSubscriberResult? answer = null)
    {
        var silo = new TestKitSilo();
        var state = Substitute.For<global::Orleans.Core.IStorage<ReducerDefinition>>();
        state.State = _reducerDefinition;
        silo.Options.StorageFactory = _ => state;
        var notifier = Substitute.For<IProjectionChangesetNotifier>();
        silo.AddProbe(_ => notifier);
        var mediator = Substitute.For<IReducerMediator>();
        mediator.When(_ => _.OnNext(
            Arg.Any<ReducerId>(),
            Arg.Any<ConnectionId>(),
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<ReduceOperation>(),
            Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call => call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(answer ?? new(ObserverSubscriberResult.Ok(_failedAt), null)));
        silo.AddService(mediator);
        silo.AddService(NullLogger<ReducerObserverSubscriber>.Instance);
        silo.AddService<TimeProvider>(TimeProvider.System);
        silo.AddService(_configurationProvider);
        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(call => call.Arg<ExpandoObject>());
        var pipeline = new ReducerPipeline(
            _readModel,
            _sink,
            new ObjectComparer(),
            compliance,
            _observerKey.EventStore,
            _observerKey.Namespace,
            _sink.EnsureProvenance);
        var factory = Substitute.For<IReducerPipelineFactory>();
        factory.Create(_observerKey.EventStore, _observerKey.Namespace, _reducerDefinition).Returns(pipeline);
        silo.AddService(factory);

        var key = _subscription.GetSubscriberKeyFor(_partition, SiloAddress.Zero).ToString();
        return await silo.CreateGrainAsync<ReducerObserverSubscriber>(key);
    }

    protected async Task ShouldParkRefusedRetry(IObserverSubscriber delivery)
    {
        await delivery.Received(1).OnNext(
            _partition,
            Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == _failedAt),
            Arg.Is<ObserverSubscriberContext>(context =>
                context.Origin == ObservationOrigin.CatchUp && context.RetriesFailedPartition == true && context.RetryPosition == _storedPosition));
        await _observer.Received(1).PartitionFailed(
            _partition,
            _failedAt,
            Arg.Is<IEnumerable<string>>(messages => messages.SequenceEqual(new[] { ObserverSubscriberResult.RefusedRetryReason })),
            Arg.Any<string>(),
            FailureKind.Handling,
            null,
            null,
            WebhookDeliveryFailurePolicy.ParkPartition);
    }

    async Task SetUpTarget(Key partition, ObserverType observerType, Type subscriberType, bool hasStoredState = true)
    {
        _partition = partition;
        _subscription = new(_observerKey.ObserverId, _observerKey, [], subscriberType, SiloAddress.Zero);
        if (observerType == ObserverType.Reducer)
        {
            _subscription = _subscription with { Targets = [new(SiloAddress.Zero, new ConnectedClient { ConnectionId = "reducer-client" })] };
        }
        _observer.GetSubscription().Returns(_subscription);

        var schema = partition.Value is Guid
            ? await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"id":{"type":"string","format":"uuid"}}}""")
            : new JsonSchema();
        _readModel = new(
            "counter",
            "Counters",
            "Counter",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            observerType == ObserverType.Projection ? ReadModelObserverType.Projection : ReadModelObserverType.Reducer,
            _observerKey.ObserverId.Value,
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        _readModelGrain = Substitute.For<IReadModel>();
        _readModelGrain.GetDefinition().Returns(_readModel);
        _silo.AddProbe(_ => _readModelGrain);
        _sink = new InMemorySink(_readModel, new TypeFormats());
        _storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Sinks.GetFor(_readModel).Returns(_sink);

        if (hasStoredState)
        {
            var stored = EventAt(_storedPosition);
            var state = new ExpandoObject();
            ((IDictionary<string, object?>)state)["count"] = 1;
            var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), stored, new ExpandoObject());
            changeset.ReplaceState(state, [new PropertyDifference(new PropertyPath("count"), null, 1)]);
            await _sink.ApplyChanges(partition, changeset, _storedPosition, SinkWriteMode.Always);
        }

        _eventCursor.Current.Returns([EventAt(_failedAt)]);
    }

    AppendedEvent EventAt(EventSequenceNumber position) => new(
        EventContext.EmptyWithEventSourceId(_partition) with { SequenceNumber = position }, new ExpandoObject());

    async Task PrepareRecovery(ObserverType observerType, ReplayEpoch? replayEpoch, EventSequenceNumber? replayUpTo)
    {
        var jobTypes = Substitute.For<IJobTypes>();
        jobTypes.GetFor(Arg.Any<Type>()).Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType("RetryFailedPartition")));
        var storage = Substitute.For<IJobsStorage>();
        storage.GetFor(_observerKey.EventStore.Value, _observerKey.Namespace.Value)
            .Returns(new JobsStorage(Substitute.For<IJobStorage>(), Substitute.For<IJobStepStorage>()));
        var jobSilo = new TestKitSilo();
        jobSilo.AddService(_storage);
        jobSilo.AddService(jobTypes);
        jobSilo.AddService(storage);
        jobSilo.AddService(new JsonSerializerOptions());
        jobSilo.AddService(NullLogger<RetryFailedPartition>.Instance);
        jobSilo.AddService(NullLogger<IJob>.Instance);
        jobSilo.AddService(NullLogger<ObserverManager<IJobObserver>>.Instance);
        jobSilo.AddService<ILoggerFactory>(NullLoggerFactory.Instance);
        var job = await jobSilo.CreateGrainAsync<TestableRetryFailedPartition>(JobId.New(), new JobKey(_observerKey.EventStore.Value, _observerKey.Namespace.Value));
        var request = new RetryFailedPartitionRequest(_observerKey, observerType, _partition, _failedAt, []) { ReplayEpoch = replayEpoch, ReplayUpTo = replayUpTo };
        var steps = await job.PrepareRecoverySteps(request);
        (await _jobStep.Prepare(steps[0].Request)).IsSuccess.ShouldBeTrue();
    }

    protected async Task<ProjectionObserverSubscriber> ActivateSubscriber()
    {
        var silo = new TestKitSilo();
        var projectionGrain = Substitute.For<ProjectionGrain>();
        projectionGrain.GetDefinition().Returns(_projectionDefinition);
        silo.AddProbe(_ => projectionGrain);
        silo.AddProbe(_ => _readModelGrain);
        var notifier = Substitute.For<IProjectionChangesetNotifier>();
        silo.AddProbe(_ => notifier);
        silo.AddService(_projectionFactory);
        silo.AddService(_storage);
        silo.AddService(Substitute.For<IExpandoObjectConverter>());
        silo.AddService(Substitute.For<EngineProjectionsManager>());
        silo.AddService(NullLogger<ProjectionObserverSubscriber>.Instance);

        var change = Substitute.For<ICanPerformProjectionPipelineStep>();
#pragma warning disable CA2012 // NSubstitute captures the configured call; each invocation returns a fresh value task.
        change.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            _handledContexts.Add(context);
            var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), context.Event, new ExpandoObject());
            var state = new ExpandoObject();
            ((IDictionary<string, object?>)state)["count"] = 2;
            changeset.ReplaceState(state, [new PropertyDifference(new PropertyPath("count"), 1, 2)]);
            return ValueTask.FromResult(context with { Key = _partition, Changeset = changeset, IsNewInstance = false });
        });
#pragma warning restore CA2012
        var changesets = Substitute.For<IChangesetStorage>();
        var save = new SaveChanges(_sink, changesets, true, NullLogger<SaveChanges>.Instance);
        var pipeline = new ProjectionPipeline(
            _projection,
            _sink,
            changesets,
            new ObjectComparer(),
            [change, save],
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            _sink.EnsureProvenance);
        var pipelines = Substitute.For<IProjectionPipelineManager>();
        pipelines.GetFor(_observerKey.EventStore, _observerKey.Namespace, _projection).Returns(pipeline);
        silo.AddService(pipelines);

        var key = _subscription.GetSubscriberKeyFor(_partition, SiloAddress.Zero).ToString();
        var runtime = Substitute.For<IGrainReferenceRuntime>();
        runtime.Cast(Arg.Any<IAddressable>(), typeof(INotifyProjectionDefinitionsChanged)).Returns(Substitute.For<INotifyProjectionDefinitionsChanged>());
        var activation = (TestGrainActivationContext)silo.GetOrAddGrainContext<ProjectionObserverSubscriber>(IdSpan.Create(key));
        var reference = new GrainReferenceShared(activation.GrainId.Type, default, 0, runtime, default, null!, null!, silo.ServiceProvider);
        activation.GrainReference = Substitute.For<GrainReference>(reference, activation.GrainId.Key);
        return await silo.CreateGrainAsync<ProjectionObserverSubscriber>(key);
    }

    void Destroy() => _sink.Dispose();
}
