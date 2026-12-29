// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_instance_by_key;

public class and_the_reducer_session_read_produces_no_state : given.all_dependencies
{
    GetInstanceByKeyResponse _result = null!;

    void Establish()
    {
        _readModelDefinition = _readModelDefinition with
        {
            ObserverType = Concepts.ReadModels.ReadModelObserverType.Reducer,
            ObserverIdentifier = "my-reducer"
        };
        _readModel.GetDefinition().Returns(_readModelDefinition);

        var observer = Substitute.For<IObserver>();
        _grainFactory.GetGrain<IObserver>(Arg.Any<string>()).Returns(observer);

        var reducerEventType = new EventType("my-event", 1);
        observer.GetSubscription().Returns(new ObserverSubscription(
            "my-reducer",
            new ObserverKey("my-reducer", "test-store", "test-namespace", "event-log"),
            [reducerEventType],
            typeof(IReducerObserverSubscriber),
            SiloAddress.Zero,
            new ConnectedClient { ConnectionId = "connection-id" }));
        observer.GetEventTypes().Returns([reducerEventType]);

        var eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns([
            new AppendedEvent(EventContext.EmptyWithEventSourceId("read-model-key") with { SequenceNumber = 42 }, new ExpandoObject())
        ]);
        eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: "read-model-key", eventTypes: Arg.Any<IEnumerable<EventType>>())
            .Returns(cursor);
        _namespaceStorage.GetEventSequence("event-log").Returns(eventSequenceStorage);

        _reducerMediator
            .When(_ => _.OnNext(
                "my-reducer",
                "connection-id",
                "test-store",
                "test-namespace",
                Arg.Any<ReduceOperation>(),
                Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call => call.Arg<TaskCompletionSource<ReducerSubscriberResult>>()
                .SetResult(new(ObserverSubscriberResult.Ok(42), null)));
    }

    async Task Because() => _result = await _service.GetInstanceByKey(new()
    {
        EventStore = "test-store",
        Namespace = "test-namespace",
        ReadModelIdentifier = _readModelDefinition.Identifier,
        EventSequenceId = "event-log",
        ReadModelKey = "read-model-key",
        SessionId = Guid.NewGuid().ToString()
    });

    [Fact] void should_return_no_instance() => _result.ReadModel.ShouldEqual("null");
}
