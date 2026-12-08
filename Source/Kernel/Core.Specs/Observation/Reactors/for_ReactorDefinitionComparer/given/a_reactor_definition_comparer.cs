// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors.for_ReactorDefinitionComparer.given;

public class a_reactor_definition_comparer : Specification
{
    protected ReactorDefinitionComparer _comparer;
    protected ReactorDefinition _first;
    protected ReactorDefinition _second;
    protected ReactorDefinitionCompareResult _result;

    void Establish()
    {
        _comparer = new();
        _first = DefinitionWith(new("FirstEvent", EventTypeGeneration.First), new("SecondEvent", EventTypeGeneration.First));
        _second = _first with { EventTypes = _first.EventTypes.ToArray() };
    }

    protected static ReactorDefinition DefinitionWith(params EventType[] eventTypes) =>
        new("the-reactor", ReactorOwner.Client, EventSequenceId.Log, eventTypes.Select(_ => new Concepts.Observation.EventTypeWithKeyExpression(_, "$.id")).ToArray());

    protected void Compare() => _result = _comparer.Compare(_first, _second);
}
