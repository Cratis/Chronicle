// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_the_reducer_returns_success_after_shutdown_cancelled_the_delivery : given.a_reducer_dispatcher
{
    readonly CancellationTokenSource _shutdown = new();
    readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IReducerObservers _observers;
    IReducerInvoker _invoker;
    ReducerHandler _reducerHandler;
    List<ReducerResult> _followUp;

    void Establish()
    {
        _observers = Substitute.For<IReducerObservers>();
        _invoker = Substitute.For<IReducerInvoker>();
        _invoker.ReadModelType.Returns(typeof(State));
        _invoker.EventTypes.Returns([new EventType("something-happened", 1)]);
        _invoker.Invoke(Arg.Any<IServiceProvider>(), Arg.Any<IEnumerable<EventAndContext>>(), Arg.Any<object?>())
            .Returns(async _ =>
            {
                _entered.TrySetResult();
                await _release.Task;
                return new ReduceResult(new State("reduced"), 4, [], string.Empty);
            });
        _reducerHandler = new(_eventStore, "reducer", typeof(object), EventSequenceId.Log, _invoker, true, _observers);
        _followUp = [];
    }

    async Task Because()
    {
        var delivery = _dispatcher.Dispatch(_reducerHandler, OperationWith(3, 4), "ns", Publish, cancellationToken: _shutdown.Token);
        await _entered.Task.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System);
        await _shutdown.CancelAsync();
        _release.TrySetResult();
        await delivery;

        var unchanged = OperationWith(5);
        unchanged.InitialStateUnchanged = true;
        await _dispatcher.Dispatch(_reducerHandler, unchanged, "ns", result =>
        {
            _followUp.Add(result);
            return true;
        });
    }

    void Destroy()
    {
        _reducerHandler.Dispose();
        _shutdown.Dispose();
    }

    [Fact] void should_not_publish_a_result() => _published.ShouldBeEmpty();

    [Fact] void should_not_notify_reducer_observers() =>
        _observers.DidNotReceiveWithAnyArgs().NotifyChange<State>(default!, default!, default, default);

    [Fact] void should_not_remember_the_discarded_state() => _followUp[0].ExceptionMessages.Single().ShouldContain("no cached state");
}
