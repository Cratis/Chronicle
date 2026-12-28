// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_publishing_the_reply_throws : given.a_reducer_dispatcher
{
    IReducerObservers _observers;
    ReducerHandler _reducerHandler;
    Exception _error;

    void Establish()
    {
        _observers = Substitute.For<IReducerObservers>();
        var invoker = Substitute.For<IReducerInvoker>();
        invoker.ReadModelType.Returns(typeof(State));
        invoker.EventTypes.Returns([new EventType("something-happened", 1)]);
        invoker.Invoke(Arg.Any<IServiceProvider>(), Arg.Any<IEnumerable<EventAndContext>>(), Arg.Any<object?>())
            .Returns(new ReduceResult(new State("reduced"), 4, [], string.Empty));
        _reducerHandler = new(_eventStore, "reducer", typeof(object), EventSequenceId.Log, invoker, true, _observers);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _dispatcher.Dispatch(_reducerHandler, OperationWith(3, 4), "ns", _ => throw new InvalidOperationException()));

        var unchanged = OperationWith(5);
        unchanged.InitialStateUnchanged = true;
        await _dispatcher.Dispatch(_reducerHandler, unchanged, "ns", Publish);
    }

    void Destroy() => _reducerHandler.Dispose();

    [Fact] void should_surface_the_exception() => _error.ShouldBeOfExactType<InvalidOperationException>();

    [Fact] void should_not_notify_reducer_observers() =>
        _observers.DidNotReceiveWithAnyArgs().NotifyChange<State>(default!, default!, default, default);

    [Fact] void should_not_remember_the_unsent_state() => _published[0].State.ShouldEqual(ObservationState.Failed);
}
