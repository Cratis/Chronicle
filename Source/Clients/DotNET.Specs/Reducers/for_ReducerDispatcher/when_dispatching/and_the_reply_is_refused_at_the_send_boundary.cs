// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_the_reply_is_refused_at_the_send_boundary : given.a_reducer_dispatcher
{
    IReducerObservers _observers;
    IReducerInvoker _invoker;
    ReducerHandler _reducerHandler;
    int _offered;

    void Establish()
    {
        _observers = Substitute.For<IReducerObservers>();
        _invoker = Substitute.For<IReducerInvoker>();
        _invoker.ReadModelType.Returns(typeof(State));
        _invoker.EventTypes.Returns([new EventType("something-happened", 1)]);
        _invoker.Invoke(Arg.Any<IServiceProvider>(), Arg.Any<IEnumerable<EventAndContext>>(), Arg.Any<object?>())
            .Returns(new ReduceResult(new State("reduced"), 4, [], string.Empty));
        _reducerHandler = new(_eventStore, "reducer", typeof(object), EventSequenceId.Log, _invoker, true, _observers);
    }

    async Task Because()
    {
        await _dispatcher.Dispatch(_reducerHandler, PageWith(("first", null, [3]), ("second", null, [4])), "ns", _ =>
        {
            _offered++;
            return false;
        });
        _invoker.ClearReceivedCalls();

        // Only a remembered state can resolve an unchanged marker, so both partitions must fail without reducing.
        var unchanged = PageWith(("first", null, [5]), ("second", null, [6]));
        foreach (var partition in unchanged.Partitions)
        {
            partition.InitialStateUnchanged = true;
        }

        await _dispatcher.Dispatch(_reducerHandler, unchanged, "ns", Publish);
    }

    void Destroy() => _reducerHandler.Dispose();

    [Fact] void should_offer_the_reply_for_sending() => _offered.ShouldEqual(1);

    [Fact] void should_not_notify_reducer_observers() =>
        _observers.DidNotReceiveWithAnyArgs().NotifyChange<State>(default!, default!, default, default);

    [Fact] void should_not_remember_the_state_of_either_partition() => _published[0].Partitions.ShouldEachConformTo(_ => _.State == ObservationState.Failed);

    [Fact] void should_not_reduce_from_a_refused_state() => _invoker.DidNotReceiveWithAnyArgs().Invoke(default!, default!, default);
}
