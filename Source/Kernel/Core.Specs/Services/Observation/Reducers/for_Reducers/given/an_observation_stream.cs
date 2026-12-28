// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers.given;

public class an_observation_stream : Specification
{
    protected readonly Subject<ReducerMessage> _messages = new();
    protected readonly List<ReduceOperationMessage> _deliveries = [];
    protected ReducerEventsObserver _deliver;
    protected ReducerReplayObserver _replay;
    protected ReducerPageObserver _deliverPage;
    protected readonly TaskCompletionSource _pagesSubscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IDisposable _subscription;

    private protected virtual IActivitySource<Reducers> CreateActivitySource() => new ActivitySource<Reducers>();

    protected virtual PageDelivery? PageDelivery => null;

    protected virtual StateCaching? StateCaching => null;

    protected virtual IExpandoObjectConverter CreateExpandoObjectConverter() => Substitute.For<IExpandoObjectConverter>();

    protected virtual JsonSchema CreateSchema() => new() { Properties = { ["id"] = new JsonSchemaProperty { Type = JsonObjectType.String } } };

    async Task Establish()
    {
        var subscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediator = Substitute.For<IReducerMediator>();
        mediator.Disconnected(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReducerEventsObserver>(), Arg.Any<ReducerReplayObserver>()).Returns(true);
        mediator.When(_ => _.Subscribe(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReducerEventsObserver>()))
            .Do(call => _deliver = call.Arg<ReducerEventsObserver>());
        mediator.When(_ => _.SubscribePages(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReducerPageObserver>(), Arg.Any<Concepts.Observation.PageDeliveryDefinition?>()))
            .Do(call =>
            {
                _deliverPage = call.Arg<ReducerPageObserver>();
                _pagesSubscribed.TrySetResult();
            });
        mediator.When(_ => _.SubscribeReplayNotifications(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReducerReplayObserver>()))
            .Do(call =>
            {
                // Replay notifications are subscribed after events, so this signals that both observers are captured.
                _replay = call.Arg<ReducerReplayObserver>();
                subscribed.TrySetResult();
            });
        var grainFactory = Substitute.For<IGrainFactory>();
        var readModel = Substitute.For<IReadModel>();
        grainFactory.GetGrain<IReadModel>(Arg.Any<string>()).Returns(readModel);
        var schema = CreateSchema();
        readModel.GetDefinition().Returns(new ReadModelDefinition(
            "model",
            "models",
            "Model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            Concepts.Sinks.SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []));
        var reducers = new Reducers(
            grainFactory,
            Substitute.For<IClientReducerSubscriptions>(),
            mediator,
            CreateExpandoObjectConverter(),
            new JsonSerializerOptions(),
            CreateActivitySource(),
            Options.Create(new ChronicleOptions()),
            AllowingConnectionOwnership.Create(),
            NullLogger<Reducers>.Instance,
            Substitute.For<IObserverRegistrationGate>(),
            NamespaceCasingContext.Create(),
            NoSiloSupervisor.Instance,
            Substitute.For<Cratis.Chronicle.ReadModels.IReadModelSinkProvenance>());
        _subscription = reducers.Observe(_messages).Subscribe(_deliveries.Add);
        _messages.OnNext(new(new(new RegisterReducer
        {
            ConnectionId = "connection",
            EventStore = "store",
            Namespace = "namespace",
            PageDelivery = PageDelivery,
            StateCaching = StateCaching,
            Reducer = new Contracts.Observation.Reducers.ReducerDefinition { ReducerId = "reducer", EventSequenceId = "event-log", ReadModel = "model" }
        })));
        await subscribed.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    protected void Reply(ulong deliveryId = 0) => _messages.OnNext(new(new(new ReducerResult
    {
        Partition = "partition",
        DeliveryId = deliveryId,
        State = ObservationState.Success,
        LastSuccessfulObservation = 12,
        ExceptionStackTrace = string.Empty
    })));

    void Destroy()
    {
        _subscription.Dispose();
        _messages.Dispose();
    }
}
