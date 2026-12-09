// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reactors.for_ReactorDefinitionComparer.when_comparing;

public class reordered_event_types : given.a_reactor_definition_comparer
{
    void Establish() => _second = _second with { EventTypes = _second.EventTypes.Reverse().ToArray() };

    void Because() => Compare();

    [Fact] void should_be_same() => _result.ShouldEqual(ReactorDefinitionCompareResult.Same);
}
