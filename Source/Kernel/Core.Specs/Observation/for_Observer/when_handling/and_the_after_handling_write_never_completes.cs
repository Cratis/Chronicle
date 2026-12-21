// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_after_handling_write_never_completes : given.an_observer_whose_handling_write_stalls
{
    Exception? _error;
    int _writesAfterRelease;
    int _writesAfterNextChange;

    void Establish() =>
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(_ =>
        {
            _stateWrite.Block = true;
            return ObserverSubscriberResult.Ok(42UL);
        });

    async Task Because()
    {
        int writesBeforeRelease;
        try
        {
            _error = await HandleWhileTheWriteStalls();
            writesBeforeRelease = _stateWrite.Completed;
        }
        finally
        {
            _stateWrite.Release.TrySetResult();
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10), TimeProvider.System);
        while (_stateWrite.Completed <= writesBeforeRelease)
        {
            deadline.Token.ThrowIfCancellationRequested();
            await Task.Yield();
        }

        _writesAfterRelease = _stateWrite.Completed;
        await _observer.SetHandledStats(1);
        _writesAfterNextChange = _stateWrite.Completed;
    }

    [Fact] void should_complete_handling() => _error.ShouldBeNull();
    [Fact] void should_deliver_once() => _subscriber.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_request_deactivation() => DeactivationRequests.ShouldEqual(1);
    [Fact] void should_not_write_state_again() => _writesAfterNextChange.ShouldEqual(_writesAfterRelease);
}
