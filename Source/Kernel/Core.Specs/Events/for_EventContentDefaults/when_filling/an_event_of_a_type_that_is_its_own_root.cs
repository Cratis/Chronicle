// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_of_a_type_that_is_its_own_root : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object","properties":{
          "unit":{"type":"string","default":"each"},
          "next":{"$ref":"#"}}}
        """);

    AppendedEvent _result;

    void Because() => _result = _defaults.Fill(EventWith("{}"), _schema);

    [Fact] void should_fill_the_default() => Content(_result)["unit"].ShouldEqual("each");
}
