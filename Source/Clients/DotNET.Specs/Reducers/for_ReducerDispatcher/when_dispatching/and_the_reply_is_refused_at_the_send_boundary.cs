// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_the_reply_is_refused_at_the_send_boundary : given.a_reducer_dispatcher
{
    readonly List<ReducerResult> _followUp = [];
    IReducerObservers _observers;
    ReducerHandler _reducerHandler;
    int _offered;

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
        await _dispatcher.Dispatch(_reducerHandler, OperationWith(3, 4), "ns", _ =>
        {
            _offered++;
            return false;
        });

        var unchanged = OperationWith(5);
        unchanged.InitialStateUnchanged = true;
        await _dispatcher.Dispatch(_reducerHandler, unchanged, "ns", result =>
        {
            _followUp.Add(result);
            return true;
        });
    }

    void Destroy() => _reducerHandler.Dispose();

    [Fact] void should_offer_the_reply_for_sending() => _offered.ShouldEqual(1);

    [Fact] void should_not_notify_reducer_observers() =>
        _observers.DidNotReceiveWithAnyArgs().NotifyChange<State>(default!, default!, default, default);

    [Fact] void should_not_remember_the_refused_state() => _followUp[0].ExceptionMessages.Single().ShouldContain("no cached state");
}
