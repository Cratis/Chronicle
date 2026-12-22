// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering_fluently;

public class and_the_history_was_withheld : given.an_observed_reactor_stream
{
    [Theory]
    [InlineData(1U, 2U, true, true)]
    [InlineData(2U, 2U, true, false)]
    [InlineData(2U, 1U, true, false)]
    [InlineData(1U, 2U, false, false)]
    public async Task should_fail_only_a_handler_for_an_earlier_generation(uint target, uint delivered, bool withheld, bool fails)
    {
        var subscribed = new EventType(_orderPlaced.Id, target);
        _eventTypes.GetEventTypeFor(typeof(OrderPlaced)).Returns(subscribed);
        await _reactors.Register("orders", reactor => reactor.On<OrderPlaced>(_ => { }));

        Deliver(new EventType(_orderPlaced.Id, delivered), "{\"orderNumber\":\"42\"}", historyWithheld: withheld);
        var result = await _result.Task.WaitAsync(TimeSpan.FromSeconds(10));

        result.ExceptionMessages.Contains(new EventGenerationWithheld(_orderPlaced.Id, target, 12UL).Message).ShouldEqual(fails);
        _deserialized.Count.ShouldEqual(fails ? 0 : 1);
    }
}
