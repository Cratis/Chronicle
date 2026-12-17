// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_redaction_of_a_subscribed_type_is_in_the_gap : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish()
    {
        var original = EventAt(11);
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)[RedactionEventContent.OriginalEventTypeField] = event_type.Id.Value;
        _log.Add(original with
        {
            Context = original.Context with { EventType = new(GlobalEventTypes.Redaction, EventTypeGeneration.First) },
            Content = content
        });
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_deliver_the_redaction() => _delivered.ShouldEqual(_log);
}
