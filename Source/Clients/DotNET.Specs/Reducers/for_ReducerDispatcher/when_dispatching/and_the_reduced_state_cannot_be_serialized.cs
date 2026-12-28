// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_the_reduced_state_cannot_be_serialized : given.a_reducer_dispatcher
{
    IReducerObservers _observers;
    ReducerHandler _reducerHandler;

    void Establish()
    {
        _jsonSerializerOptions.Converters.Add(new UnserializableState());
        _observers = Substitute.For<IReducerObservers>();
        var invoker = Substitute.For<IReducerInvoker>();
        invoker.ReadModelType.Returns(typeof(State));
        invoker.EventTypes.Returns([new EventType("something-happened", 1)]);
        invoker.Invoke(Arg.Any<IServiceProvider>(), Arg.Any<IEnumerable<EventAndContext>>(), Arg.Any<object?>())
            .Returns(new ReduceResult(new State("reduced"), 4, [], string.Empty));
        _reducerHandler = new(_eventStore, "reducer", typeof(object), EventSequenceId.Log, invoker, true, _observers);
    }

    Task Because() => _dispatcher.Dispatch(_reducerHandler, OperationWith(3, 4), "ns", Publish);

    void Destroy() => _reducerHandler.Dispose();

    [Fact] void should_report_the_partition_as_failed() => _published[0].State.ShouldEqual(ObservationState.Failed);

    [Fact] void should_not_notify_reducer_observers() =>
        _observers.DidNotReceiveWithAnyArgs().NotifyChange<State>(default!, default!, default, default);

    sealed class UnserializableState : JsonConverter<State>
    {
        public override State Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, State value, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
