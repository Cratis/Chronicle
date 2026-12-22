// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_whose_defaults_double_at_every_level : given.types_that_double_at_every_level
{
    /* An absent value becomes an empty object that lacks two others, which would create 2^40 objects. */
    static readonly JsonSchema _schema = SchemaWithReference("""{"default":{}}""");

    AppendedEvent _event;
    AppendedEvent _result;

    void Establish() => _event = EventWith("""{"name":"a"}""");

    void Because() => _result = _defaults.Fill(_event, _schema);

    [Fact] void should_leave_the_event_as_stored() => _result.ShouldBeSame(_event);
}
