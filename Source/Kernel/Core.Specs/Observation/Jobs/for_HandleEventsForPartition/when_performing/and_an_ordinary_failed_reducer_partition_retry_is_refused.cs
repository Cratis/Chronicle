// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_ordinary_failed_reducer_partition_retry_is_refused : given.an_ordinary_failed_partition_retry
{
    async Task Establish()
    {
        await PrepareReducerRetry();
        var silo = new TestKitSilo();
        var state = Substitute.For<IStorage<ReducerDefinition>>();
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
            .Do(call => call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(new(ObserverSubscriberResult.Ok(_failedAt), null)));
        silo.AddService(mediator);
        silo.AddService(NullLogger<ReducerObserverSubscriber>.Instance);
        silo.AddService(_configurationProvider);
        var pipeline = new ReducerPipeline(
            _readModel,
            _sink,
            new ObjectComparer(),
            Substitute.For<IReadModelsCompliance>(),
            _observerKey.EventStore,
            _observerKey.Namespace,
            _sink.EnsureProvenance);
        var factory = Substitute.For<IReducerPipelineFactory>();
        factory.Create(_observerKey.EventStore, _observerKey.Namespace, _reducerDefinition).Returns(pipeline);
        silo.AddService(factory);

        var key = _subscription.GetSubscriberKeyFor(_partition, SiloAddress.Zero).ToString();
        var subscriber = await silo.CreateGrainAsync<ReducerObserverSubscriber>(key);
        _reducerDelivery.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => subscriber.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<ObserverSubscriberContext>()));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] Task should_park_the_reducer_at_the_refused_event() => ShouldParkRefusedRetry(_reducerDelivery);
}
