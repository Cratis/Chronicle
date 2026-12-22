// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_whose_defaults_double_in_names_that_differ_only_in_case : given.types_that_double_at_every_level
{
    static readonly JsonSchema _schema = SchemaWithReference("""{"default":{}}""", "LEFT");

    AppendedEvent _event;
    AppendedEvent _result;

    void Establish() => _event = EventWith("""{"name":"a"}""");

    void Because() => _result = _defaults.Fill(_event, _schema);

    [Fact] void should_leave_the_event_as_stored() => _result.ShouldBeSame(_event);
}
