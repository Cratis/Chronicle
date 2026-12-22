// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_the_history_was_withheld : given.a_reducer_dispatcher
{
    void Establish() => _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>())
        .Returns(new ReduceResult(null, 1, [], string.Empty));

    [Theory]
    [InlineData(1U, 2U, true, true)]
    [InlineData(2U, 2U, true, false)]
    [InlineData(3U, 2U, true, false)]
    [InlineData(1U, 2U, false, false)]
    public async Task should_fail_only_a_handler_for_an_earlier_generation(uint target, uint delivered, bool withheld, bool fails)
    {
        _handler.EventTypes.Returns([new EventType("something-happened", target)]);
        var operation = OperationWith(1);
        operation.Events[0].Context.EventType.Generation = delivered;
        operation.Events[0].HistoryWithheld = withheld;

        await _dispatcher.Dispatch(_handler, operation, "ns", Publish);

        _published[0].State.ShouldEqual(fails ? ObservationState.Failed : ObservationState.Success);
        _published[0].ExceptionMessages.Contains(new EventGenerationWithheld("something-happened", target, 1UL).Message).ShouldEqual(fails);
        _handler.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IReducerHandler.OnNext)).ShouldEqual(!fails);
    }
}
