// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.given;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.given;

public class a_subscriber_with_a_cached_pipeline : Specification
{
    protected ReducerObserverSubscriber _subscriber;
    protected ReducerDefinition _definition;
    protected IReducerPipelineFactory _pipelineFactory;
    protected IReducerMediator _mediator;
    protected IProjectionChangesetNotifier _notifier;
    protected ILogger<ReducerObserverSubscriber> _logger;
    protected IReducerPipeline _firstPipeline;
    protected IReducerPipeline _secondPipeline;
    protected DeliveryClock _clock;
    protected TestKitSilo _silo;
    protected IConfigurationForObserverProvider _configuration;
    protected readonly AnnouncedReadModels _announced = new();
    protected readonly ObserverSubscriberKey _key = new("the-reducer", "the-store", "the-namespace", EventSequenceId.Log, "the-partition", string.Empty);

    async Task Establish()
    {
        var silo = _silo = new TestKitSilo();
        _notifier = Substitute.For<IProjectionChangesetNotifier>();
        silo.AddProbe(_ => _notifier);
        _definition = CreateDefinition();
        var stateStorage = Substitute.For<IStorage<ReducerDefinition>>();
        stateStorage.State = _definition;
        silo.Options.StorageFactory = _ => stateStorage;

        _firstPipeline = Substitute.For<IReducerPipeline>();
        _secondPipeline = Substitute.For<IReducerPipeline>();
        _pipelineFactory = Substitute.For<IReducerPipelineFactory>();
        var callCount = 0;
        _pipelineFactory.Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>()).Returns(_ =>
        {
            callCount++;
            return callCount == 1 ? _firstPipeline : _secondPipeline;
        });
        silo.AddService(_pipelineFactory);
        silo.AddService<IAnnouncedReadModels>(_announced);

        _mediator = Substitute.For<IReducerMediator>();
        _mediator.When(_ => _.OnNext(
                Arg.Any<ReducerId>(),
                Arg.Any<Cratis.Chronicle.Concepts.Clients.ConnectionId>(),
                Arg.Any<EventStoreName>(),
                Arg.Any<EventStoreNamespaceName>(),
                Arg.Any<ReduceOperation>(),
                Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(callInfo => callInfo.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(
                new ReducerSubscriberResult(ObserverSubscriberResult.Ok(42), null)));
        silo.AddService(_mediator);

        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>()).Returns(async callInfo =>
        {
            await callInfo.Arg<ReducerDelegate>()([], null);
            return null;
        });
        _secondPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>()).Returns(async callInfo =>
        {
            await callInfo.Arg<ReducerDelegate>()([], null);
            return null;
        });

        _configuration = Substitute.For<IConfigurationForObserverProvider>();
        _configuration.GetFor(Arg.Any<string>()).Returns(new Observers());
        silo.AddService(_configuration);

        _clock = new DeliveryClock();
        silo.AddService<TimeProvider>(_clock);

        _logger = Substitute.For<ILogger<ReducerObserverSubscriber>>();
        _logger.IsEnabled(LogLevel.Error).Returns(true);
        silo.AddService(_logger);

        _subscriber = await silo.CreateGrainAsync<ReducerObserverSubscriber>(_key.ToString());
        _pipelineFactory.ClearReceivedCalls();
    }

    static ReducerDefinition CreateDefinition() => new(
        "the-reducer",
        EventSequenceId.Log,
        [],
        "the-model",
        true,
        []);
}
