// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerDefinitionComparer.when_comparing;

public class reordered_event_types : given.two_definitions
{
    void Establish()
    {
        _previous = _previous with
        {
            EventTypes = [.. _previous.EventTypes, new(new EventType("other-event", 1), WellKnownExpressions.EventSourceId)]
        };
        _current = _current with { EventTypes = _previous.EventTypes.Reverse().ToArray() };
    }

    void Because() => _result = _comparer.Compare(_previous, _current);

    [Fact] void should_be_same() => _result.ShouldEqual(ReducerDefinitionCompareResult.Same);
}
