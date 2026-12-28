// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_an_observer_throws_when_notified : given.a_reducer_dispatcher
{
    IReducerObservers _observers;
    ReducerHandler _reducerHandler;
    Exception _error;

    void Establish()
    {
        _observers = Substitute.For<IReducerObservers>();
        _observers
            .When(_ => _.NotifyChange(Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReadModelKey>(), Arg.Any<State>(), Arg.Any<bool>()))
            .Do(_ => throw new InvalidOperationException("watcher failed"));
        var invoker = Substitute.For<IReducerInvoker>();
        invoker.ReadModelType.Returns(typeof(State));
        invoker.EventTypes.Returns([new EventType("something-happened", 1)]);
        invoker.Invoke(Arg.Any<IServiceProvider>(), Arg.Any<IEnumerable<EventAndContext>>(), Arg.Any<object?>())
            .Returns(new ReduceResult(new State("reduced"), 4, [], string.Empty));
        _reducerHandler = new(_eventStore, "reducer", typeof(object), EventSequenceId.Log, invoker, true, _observers);
    }

    async Task Because() => _error = await Catch.Exception(() => _dispatcher.Dispatch(
        _reducerHandler,
        PageWith(("first", null, [3]), ("second", null, [4])),
        "ns",
        Publish));

    void Destroy() => _reducerHandler.Dispose();

    [Fact] void should_not_throw() => _error.ShouldBeNull();

    [Fact] void should_publish_the_reply_once() => _published.Count.ShouldEqual(1);

    [Fact] void should_report_both_partitions_as_succeeded() => _published[0].Partitions.ShouldEachConformTo(_ => _.State == ObservationState.Success);

    [Fact] void should_still_notify_the_remaining_partitions() =>
        _observers.ReceivedWithAnyArgs(2).NotifyChange<State>(default!, default!, default, default);
}
