// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_a_replaced_stream_finishes_after_its_replacement : given.a_reducer_dispatcher
{
    const long ReplacedStream = 1;
    const long Replacement = 2;

    readonly List<object?> _initialStates = [];

    void Establish() => _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>()).Returns(call =>
    {
        _initialStates.Add(call.Arg<object?>());
        return new ReduceResult(new State("after-" + _initialStates.Count), 7, [], string.Empty);
    });

    async Task Because()
    {
        // The replacement delivers and completes between the replaced stream's reply being admitted and its state being remembered.
        await _dispatcher.Dispatch(
            _handler,
            OperationWith(6),
            "ns",
            _ =>
            {
                _dispatcher.Dispatch(_handler, OperationWith(6, 7), "ns", Publish, Replacement).GetAwaiter().GetResult();
                return true;
            },
            ReplacedStream);

        // A rejection on the replaced stream must not cost the replacement its state either.
        _dispatcher.Reject(_handler, OperationWith(7), DeliveryRejection.Stale, _ => { }, ReplacedStream);

        var unchanged = OperationWith(8);
        unchanged.InitialStateUnchanged = true;
        await _dispatcher.Dispatch(_handler, unchanged, "ns", Publish, Replacement);
    }

    [Fact] void should_reduce_from_the_state_the_replacement_returned() => _initialStates[2].ShouldEqual(new State("after-2"));
    [Fact] void should_succeed() => _published[1].State.ShouldEqual(ObservationState.Success);
}
