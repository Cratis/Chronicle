// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Reactors.for_ReactorDispatcher.when_dispatching;

public class and_the_history_was_withheld : given.a_reactor_dispatcher
{
    [Theory]
    [InlineData(1U, 2U, true, true)]
    [InlineData(2U, 2U, true, false)]
    [InlineData(3U, 2U, true, false)]
    [InlineData(1U, 2U, false, false)]
    public async Task should_fail_only_a_handler_for_an_earlier_generation(uint target, uint delivered, bool withheld, bool fails)
    {
        using var handler = new ReactorHandler(_eventStore, "reactor", typeof(NotifiedReactor), EventSequences.EventSequenceId.Log, [new EventType("something-happened", target)], _causationManager, _identityProvider);
        var events = EventsWith(5);
        events.Events[0].Context.EventType.Generation = delivered;
        events.Events[0].HistoryWithheld = withheld;

        await _dispatcher.Dispatch(handler, null, events, "ns", Publish, CancellationToken.None);

        _published[0].ExceptionMessages.Contains(new EventGenerationWithheld("something-happened", target, 5UL).Message).ShouldEqual(fails);
        _eventSerializer.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IEventSerializer.Deserialize)).ShouldEqual(!fails);
    }
}
