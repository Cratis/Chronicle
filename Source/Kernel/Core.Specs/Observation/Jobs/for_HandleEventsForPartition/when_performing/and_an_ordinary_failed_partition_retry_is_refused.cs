// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;

using EngineProjectionsManager = Cratis.Chronicle.Projections.Engine.IProjectionsManager;
using ProjectionGrain = Cratis.Chronicle.Projections.IProjection;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_ordinary_failed_partition_retry_is_refused : given.an_ordinary_failed_partition_retry
{
    async Task Establish()
    {
        await PrepareProjectionRetry(_partition);
        var subscriber = await ActivateSubscriber();
        _projectionDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] Task should_park_the_projection_at_the_refused_event() => ShouldParkRefusedRetry(_projectionDelivery);

    async Task<ProjectionObserverSubscriber> ActivateSubscriber()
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
}
